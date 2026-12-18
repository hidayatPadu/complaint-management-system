using standby_intern.Interfaces;
using standby_intern.Models;

namespace standby_intern.Endpoints;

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
