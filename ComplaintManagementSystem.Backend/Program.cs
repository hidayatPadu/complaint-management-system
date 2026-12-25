using ComplaintManagementSystem.Backend.Configuration;
using ComplaintManagementSystem.Backend.Endpoints;
using ComplaintManagementSystem.Backend.Extensions;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

// Had saiz request body Kestrel diterbitkan terus daripada FileStorageOptions.
FileStorageOptions bootstrapFileStorageOptions = builder.Configuration
    .GetSection(FileStorageOptions.SectionName)
    .Get<FileStorageOptions>() ?? new FileStorageOptions();

builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    options.Limits.MaxRequestBodySize = bootstrapFileStorageOptions.MaxMultipartRequestBytes;
});

builder.Services.AddApplicationServices(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();

ReverseProxyOptions reverseProxyOptions = app.Services
    .GetRequiredService<IOptions<ReverseProxyOptions>>()
    .Value;

if (reverseProxyOptions.Enabled)
{
    app.UseForwardedHeaders();
}

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseCors(AppPolicies.FrontendCors);

// Elak pemampatan HTTP ke atas respons login/register yang mengandungi token JWT (pencegahan serangan BREACH).
app.Use(static (context, next) =>
{
    PathString path = context.Request.Path;
    if (path.StartsWithSegments("/api/student/login", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWithSegments("/api/student/register", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWithSegments("/api/admin/login", StringComparison.OrdinalIgnoreCase))
    {
        context.Request.Headers.Remove("Accept-Encoding");
    }

    return next(context);
});

app.UseResponseCompression();

// UseRateLimiter diletakkan SELEPAS UseAuthentication supaya polisi aduan-create dapat membaca userId daripada JWT.
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapAuthEndpoints();
app.MapAdminEndpoints();
app.MapHealthEndpoints();
app.MapAduanEndpoints();

app.Run();

public partial class Program;