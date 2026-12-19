using ComplaintManagementSystem.Endpoints;
using ComplaintManagementSystem.Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplicationServices(builder.Configuration);

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();

app.MapTokenEndpoints();
app.MapHealthEndpoints();
app.MapAduanEndpoints();

app.Run();