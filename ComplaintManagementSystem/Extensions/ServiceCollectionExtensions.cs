using System.Text;
using ComplaintManagementSystem.Configuration;
using ComplaintManagementSystem.Data;
using ComplaintManagementSystem.Interfaces;
using ComplaintManagementSystem.Serialization;
using ComplaintManagementSystem.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace ComplaintManagementSystem.Extensions;

public static class ServiceCollectionExtensions
{
    private const long MaxMultipartBodyBytes = 6 * 1024 * 1024;

    public static IServiceCollection AddApplicationServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Konfigurasi JwtOptions (baca dari appsettings + User Secrets / Environment Variables)
        services
            .AddOptions<JwtOptions>()
            .BindConfiguration(JwtOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // Konfigurasi storan fail gambar aduan
        services
            .AddOptions<FileStorageOptions>()
            .BindConfiguration(FileStorageOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // Had saiz multipart form untuk muat naik gambar (5 MB fail + ruang header form)
        services.Configure<FormOptions>(options =>
        {
            options.MultipartBodyLengthLimit = MaxMultipartBodyBytes;
        });

        // Source-generated JSON (tiada reflection semasa runtime)
        services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppJsonContext.Default);
        });

        // Konfigurasi sambungan SQL Server (baca dari User Secrets / Environment Variables)
        string? connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "ConnectionStrings:DefaultConnection wajib ditetapkan (guna User Secrets atau Environment Variable).");
        }

        services.AddDbContextPool<AppDbContext>(options =>
        {
            options.UseSqlServer(connectionString, sqlOptions =>
            {
                sqlOptions.EnableRetryOnFailure();
            });
        });

        // Pengesahan JWT Bearer (kekalkan nama claim asal seperti "sub")
        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer();

        services
            .AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearerOptions, jwtOptionsAccessor) =>
            {
                JwtOptions jwtOptions = jwtOptionsAccessor.Value;

                bearerOptions.MapInboundClaims = false;
                bearerOptions.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwtOptions.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwtOptions.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SecretKey)),
                    ValidateLifetime = true,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ClockSkew = TimeSpan.FromSeconds(30)
                };
            });

        services.AddAuthorization();

        // Built-in Minimal API validation (.NET 10/11) + servis aplikasi
        services.AddValidation();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IJwtTokenService, JwtTokenGeneratorV1>();
        services.AddSingleton<IFileStorageService, LocalFileStorageService>();
        services.AddScoped<IAduanService, AduanService>();

        return services;
    }
}
