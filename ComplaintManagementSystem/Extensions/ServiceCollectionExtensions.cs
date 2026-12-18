using ComplaintManagementSystem.Configuration;
using ComplaintManagementSystem.Data;
using ComplaintManagementSystem.Interfaces;
using ComplaintManagementSystem.Serialization;
using ComplaintManagementSystem.Services;
using Microsoft.EntityFrameworkCore;

namespace ComplaintManagementSystem.Extensions;

public static class ServiceCollectionExtensions
{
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

        // Built-in Minimal API validation (.NET 10/11) + Singleton JWT Service
        services.AddValidation();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IJwtTokenService, JwtTokenGeneratorV1>();

        return services;
    }
}

