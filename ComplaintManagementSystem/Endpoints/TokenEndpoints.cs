using ComplaintManagementSystem.Interfaces;
using ComplaintManagementSystem.Models;
using Microsoft.AspNetCore.Http.HttpResults;

namespace ComplaintManagementSystem.Endpoints;

public static class TokenEndpoints
{
    public static void MapTokenEndpoints(this WebApplication app)
    {
        app.MapPost("/api/tokens", GenerateToken);
    }

    private static Ok<TokenResponse> GenerateToken(Pelajar pelajar, IJwtTokenService jwtService)
    {
        string token = jwtService.GenerateToken(pelajar.Id!.Value.ToString(), pelajar.Nama!);
        return TypedResults.Ok(new TokenResponse(token));
    }
}

