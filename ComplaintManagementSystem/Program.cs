using ComplaintManagementSystem;
using ComplaintManagementSystem.Endpoints;
using ComplaintManagementSystem.Interfaces;
using ComplaintManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Konfigurasi JwtOptions (baca dari appsettings + User Secrets / Environment Variables)
builder.Services
    .AddOptions<JwtOptions>()
    .BindConfiguration(JwtOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

// Source-generated JSON (tiada reflection semasa runtime)
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppJsonContext.Default);
});

// Konfigurasi sambungan SQL Server (baca dari User Secrets / Environment Variables)
string? connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "ConnectionStrings:DefaultConnection wajib ditetapkan (guna User Secrets atau Environment Variable).");
}

builder.Services.AddDbContextPool<AppDbContext>(options =>
{
    options.UseSqlServer(connectionString, sqlOptions =>
    {
        sqlOptions.EnableRetryOnFailure();
    });
});

// Built-in Minimal API validation (.NET 10/11) + Singleton JWT Service
builder.Services.AddValidation();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IJwtTokenService, JwtTokenGeneratorV1>();

var app = builder.Build();

// Daftar semua Minimal API endpoints
app.MapAllEndpoints();

app.Run();