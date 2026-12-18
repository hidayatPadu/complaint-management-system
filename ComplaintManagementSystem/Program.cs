using ComplaintManagementSystem.Endpoints;
using ComplaintManagementSystem.Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplicationServices(builder.Configuration);

var app = builder.Build();

app.MapTokenEndpoints();
app.MapHealthEndpoints();

app.Run();