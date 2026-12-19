using ComplaintManagementSystem.Data;
using ComplaintManagementSystem.Models.Common;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace ComplaintManagementSystem.Endpoints;

public static class HealthEndpoints
{
    private static readonly TimeSpan HealthCheckTimeout = TimeSpan.FromSeconds(3);

    public static void MapHealthEndpoints(this WebApplication app)
    {
        app.MapGet("/api/health/db", CheckDatabaseAsync);
    }

    private static async Task<Results<Ok<DatabaseHealthResponse>, StatusCodeHttpResult>> CheckDatabaseAsync(
        AppDbContext dbContext,
        IHostEnvironment environment,
        CancellationToken cancellationToken)
    {
        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(HealthCheckTimeout);

        bool canConnect;
        try
        {
            canConnect = await dbContext.Database.CanConnectAsync(timeoutCts.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return TypedResults.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        if (!canConnect)
        {
            return TypedResults.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        // Elak mendedahkan nama dalaman database di persekitaran Production.
        string databaseLabel = environment.IsDevelopment()
            ? dbContext.Database.GetDbConnection().Database
            : "SqlServer";

        return TypedResults.Ok(new DatabaseHealthResponse("Connected", databaseLabel));
    }
}
