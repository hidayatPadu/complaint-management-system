using ComplaintManagementSystem.Interfaces;
using ComplaintManagementSystem.Models;

namespace ComplaintManagementSystem.Endpoints;

public static class ApiEndpoints
{
    public static void MapAllEndpoints(this WebApplication app)
    {
        app.MapPost("/api/tokens", (Pelajar pelajar, IJwtTokenService jwtService) =>
        {
            var token = jwtService.GenerateToken(pelajar.Id!.Value.ToString(), pelajar.Nama!);
            return TypedResults.Ok(new TokenResponse(token));
        });
    }
}
