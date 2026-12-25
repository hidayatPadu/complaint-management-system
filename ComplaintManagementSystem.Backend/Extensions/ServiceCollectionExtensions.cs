using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using ComplaintManagementSystem.Backend.Configuration;
using ComplaintManagementSystem.Backend.Data;
using ComplaintManagementSystem.Backend.Data.CompiledModels;
using ComplaintManagementSystem.Backend.Data.Entities;
using ComplaintManagementSystem.Backend.Interfaces;
using ComplaintManagementSystem.Backend.Models.Common;
using ComplaintManagementSystem.Backend.Serialization;
using ComplaintManagementSystem.Backend.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ComplaintManagementSystem.Backend.Extensions;

public static class ServiceCollectionExtensions
{
    private static readonly string[] CompressibleMimeTypes =
    [
        "application/json",
        "application/problem+json",
        "text/plain"
    ];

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

        // Konfigurasi Reverse Proxy (ForwardedHeaders) yang hanya mempercayai proksi yang didaftarkan.
        services
            .AddOptions<ReverseProxyOptions>()
            .BindConfiguration(ReverseProxyOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services
            .AddOptions<ForwardedHeadersOptions>()
            .Configure<IOptions<ReverseProxyOptions>>((forwardedOptions, proxyOptionsAccessor) =>
            {
                ReverseProxyOptions proxyOptions = proxyOptionsAccessor.Value;

                forwardedOptions.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                forwardedOptions.ForwardLimit = proxyOptions.ForwardLimit;
                forwardedOptions.KnownProxies.Clear();
                forwardedOptions.KnownIPNetworks.Clear();

                foreach (string proxyIp in proxyOptions.KnownProxies)
                {
                    if (!IPAddress.TryParse(proxyIp, out IPAddress? parsedProxy))
                    {
                        throw new InvalidOperationException(
                            $"ReverseProxy:KnownProxies mengandungi alamat IP tidak sah: '{proxyIp}'.");
                    }

                    forwardedOptions.KnownProxies.Add(parsedProxy);
                }

                foreach (string networkCidr in proxyOptions.KnownNetworks)
                {
                    if (!System.Net.IPNetwork.TryParse(networkCidr, out System.Net.IPNetwork parsedNetwork))
                    {
                        throw new InvalidOperationException(
                            $"ReverseProxy:KnownNetworks mengandungi CIDR tidak sah: '{networkCidr}'.");
                    }

                    forwardedOptions.KnownIPNetworks.Add(parsedNetwork);
                }
            });

        // Konfigurasi CORS ketat (tiada AllowAnyOrigin; kosong secara lalai dalam Production).
        services
            .AddOptions<CorsOptions>()
            .BindConfiguration(CorsOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddCors();

        services
            .AddOptions<Microsoft.AspNetCore.Cors.Infrastructure.CorsOptions>()
            .Configure<IOptions<CorsOptions>>((corsOptions, appCorsAccessor) =>
            {
                string[] allowedOrigins = appCorsAccessor.Value.AllowedOrigins;

                corsOptions.AddPolicy(AppPolicies.FrontendCors, policy =>
                {
                    if (allowedOrigins.Length > 0)
                    {
                        policy.WithOrigins(allowedOrigins);
                    }

                    policy
                        .WithMethods("GET", "POST", "PATCH", "OPTIONS")
                        .WithHeaders("Authorization", "Content-Type", "Idempotency-Key")
                        .WithExposedHeaders("Retry-After", "Location")
                        .SetPreflightMaxAge(TimeSpan.FromMinutes(10));
                });
            });

        // Had saiz multipart form diterbitkan terus daripada FileStorageOptions (elak nilai hardcode).
        services
            .AddOptions<FormOptions>()
            .Configure<IOptions<FileStorageOptions>>((formOptions, fileStorageAccessor) =>
            {
                formOptions.MultipartBodyLengthLimit = fileStorageAccessor.Value.MaxMultipartRequestBytes;
            });

        // Source-generated JSON + tolak duplicate property keys (keselamatan parsing)
        services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.AllowDuplicateProperties = false;
            options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppJsonContext.Default);
        });

        services.AddProblemDetails();

        // Pemampatan respons Brotli/Gzip untuk JSON/teks (imej tidak dimampatkan; endpoint login/register disekat dalam Program.cs).
        services.AddResponseCompression(options =>
        {
            options.EnableForHttps = true;
            options.Providers.Add<BrotliCompressionProvider>();
            options.Providers.Add<GzipCompressionProvider>();
            options.MimeTypes = CompressibleMimeTypes;
        });

        services.Configure<BrotliCompressionProviderOptions>(options =>
        {
            options.Level = CompressionLevel.Fastest;
        });

        services.Configure<GzipCompressionProviderOptions>(options =>
        {
            options.Level = CompressionLevel.Fastest;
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
            options.UseModel(AppDbContextModel.Instance);
            options.UseSqlServer(connectionString, sqlOptions =>
            {
                sqlOptions.EnableRetryOnFailure();
            });
        });

        // Pengesahan JWT Bearer (kekalkan nama claim asal seperti "sub" dan "role")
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
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = JwtRegisteredClaimNames.Name,
                    RoleClaimType = "role"
                };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(AppPolicies.PelajarSah, policy =>
            {
                policy.RequireAuthenticatedUser();
                policy.RequireRole(AppPolicies.RolePelajar);
            })
            .AddPolicy(AppPolicies.AdminSah, policy =>
            {
                policy.RequireAuthenticatedUser();
                policy.RequireRole(AppPolicies.RoleAdmin);
            });

        // Rate Limiting: JSON source-generated + header Retry-After + partition ikut userId bagi muat naik aduan.
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = WriteRateLimitRejectedResponseAsync;

            options.AddPolicy(AppPolicies.AuthLoginRateLimit, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: GetClientPartitionKey(httpContext),
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 10,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    }));

            options.AddPolicy(AppPolicies.AuthRegisterRateLimit, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: GetClientPartitionKey(httpContext),
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 5,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    }));

            options.AddPolicy(AppPolicies.ApiGeneralRateLimit, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: GetClientPartitionKey(httpContext),
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 100,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    }));

            options.AddPolicy(AppPolicies.AduanCreateRateLimit, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: GetUserOrClientPartitionKey(httpContext),
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 5,
                        Window = TimeSpan.FromMinutes(5),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    }));

            options.AddPolicy(AppPolicies.HealthCheckRateLimit, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: GetClientPartitionKey(httpContext),
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 60,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    }));
        });

        // Built-in Minimal API validation (.NET 10/11) + servis aplikasi
        services.AddValidation();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher<Admin>, PasswordHasher<Admin>>();
        services.AddSingleton<IPasswordHasher<Pelajar>, PasswordHasher<Pelajar>>();
        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        services.AddSingleton<IFileStorageService, LocalFileStorageService>();
        services.AddSingleton<IAccountStatusCache, MemoryAccountStatusCache>();
        services.AddSingleton<IIdempotencyService, MemoryIdempotencyService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IAdminService, AdminService>();
        services.AddScoped<IAduanService, AduanService>();

        return services;
    }

    private static async ValueTask WriteRateLimitRejectedResponseAsync(
        Microsoft.AspNetCore.RateLimiting.OnRejectedContext context,
        CancellationToken cancellationToken)
    {
        HttpResponse response = context.HttpContext.Response;
        if (response.HasStarted || cancellationToken.IsCancellationRequested)
        {
            return;
        }

        response.StatusCode = StatusCodes.Status429TooManyRequests;

        int retryAfterSeconds = 60;
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan retryAfter))
        {
            retryAfterSeconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
        }

        response.Headers.RetryAfter = retryAfterSeconds.ToString();

        RateLimitErrorResponse payload = new(
            Title: "Terlalu banyak permintaan",
            Detail: $"Had permintaan telah dicapai. Sila cuba semula selepas {retryAfterSeconds} saat.",
            Status: StatusCodes.Status429TooManyRequests,
            RetryAfterSeconds: retryAfterSeconds);

        response.ContentType = "application/json; charset=utf-8";

        try
        {
            await JsonSerializer.SerializeAsync(
                response.Body,
                payload,
                AppJsonContext.Default.RateLimitErrorResponse,
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Klien memutuskan sambungan sebelum badan respons 429 selesai dihantar.
        }
    }

    private static string GetClientPartitionKey(HttpContext httpContext)
    {
        return httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }

    private static string GetUserOrClientPartitionKey(HttpContext httpContext)
    {
        if (httpContext.User.TryGetUserId(out Guid userId))
        {
            return $"user:{userId:N}";
        }

        return $"ip:{GetClientPartitionKey(httpContext)}";
    }
}
