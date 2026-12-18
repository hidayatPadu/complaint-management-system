using ComplaintManagementSystem.Interfaces;
using ComplaintManagementSystem.Models;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace ComplaintManagementSystem.Endpoints;

public static class ApiEndpoints
{
    public static void MapAllEndpoints(this WebApplication app)
    {
        app.MapPost("/api/tokens", GenerateToken);
        app.MapGet("/api/health/db", CheckDatabaseAsync);
    }

    private static Ok<TokenResponse> GenerateToken(Pelajar pelajar, IJwtTokenService jwtService)
    {
        string token = jwtService.GenerateToken(pelajar.Id!.Value.ToString(), pelajar.Nama!);
        return TypedResults.Ok(new TokenResponse(token));
    }

    private static async Task<Results<Ok<DatabaseHealthResponse>, StatusCodeHttpResult>> CheckDatabaseAsync(
        AppDbContext dbContext,
        CancellationToken cancellationToken)
    {
        bool canConnect = await dbContext.Database.CanConnectAsync(cancellationToken);
        if (!canConnect)
        {
            return TypedResults.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        string databaseName = dbContext.Database.GetDbConnection().Database;
        return TypedResults.Ok(new DatabaseHealthResponse("Connected", databaseName));
    }
}
