using ComplaintManagementSystem.Frontend;
using ComplaintManagementSystem.Frontend.Configuration;
using ComplaintManagementSystem.Frontend.Interfaces;
using ComplaintManagementSystem.Frontend.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Extensions.Configuration;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

ApiOptions apiOptions = builder.Configuration
    .GetSection(ApiOptions.SectionName)
    .Get<ApiOptions>() ?? new ApiOptions();

Uri apiBaseUri = apiOptions.ResolveBaseUri(builder.HostEnvironment.BaseAddress);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(apiOptions);
builder.Services.AddScoped<ITokenStorage, BrowserSessionTokenStorage>();
builder.Services.AddScoped<IAuthStateService, AuthStateService>();
builder.Services.AddScoped<IImageBlobInterop, ImageBlobInterop>();
builder.Services.AddScoped<BearerTokenHandler>();

builder.Services.AddScoped(serviceProvider =>
{
    BearerTokenHandler handler = serviceProvider.GetRequiredService<BearerTokenHandler>();
    handler.InnerHandler = new HttpClientHandler();

    return new HttpClient(handler)
    {
        BaseAddress = apiBaseUri
    };
});

builder.Services.AddScoped<IHealthApiClient, HealthApiClient>();
builder.Services.AddScoped<IAuthApiClient, AuthApiClient>();
builder.Services.AddScoped<IStudentAduanApiClient, StudentAduanApiClient>();
builder.Services.AddScoped<IAdminApiClient, AdminApiClient>();

WebAssemblyHost host = builder.Build();
IAuthStateService authStateService = host.Services.GetRequiredService<IAuthStateService>();
await authStateService.InitializeAsync();
await host.RunAsync();
