using ComplaintManagementSystem.Data;
using ComplaintManagementSystem.Models;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace ComplaintManagementSystem.Endpoints;

public static class HealthEndpoints
{
    public static void MapHealthEndpoints(this WebApplication app)
    {
        app.MapGet("/api/health/db", CheckDatabaseAsync);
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

