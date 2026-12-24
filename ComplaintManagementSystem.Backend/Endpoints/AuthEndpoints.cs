using ComplaintManagementSystem.Backend.Configuration;
using ComplaintManagementSystem.Backend.Interfaces;
using ComplaintManagementSystem.Backend.Models.Auth;
using ComplaintManagementSystem.Backend.Models.Common;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace ComplaintManagementSystem.Backend.Endpoints;

public static class AuthEndpoints
{
    private const long MaxAuthRequestBytes = 16 * 1024;

    public static void MapAuthEndpoints(this WebApplication app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/student");

        group.MapPost("/register", RegisterAsync)
            .AllowAnonymous()
            .RequireRateLimiting(AppPolicies.AuthRegisterRateLimit)
            .WithMetadata(new RequestSizeLimitAttribute(MaxAuthRequestBytes));

        group.MapPost("/login", LoginAsync)
            .AllowAnonymous()
            .RequireRateLimiting(AppPolicies.AuthLoginRateLimit)
            .WithMetadata(new RequestSizeLimitAttribute(MaxAuthRequestBytes));
    }

    private static async Task<Results<Created<AuthTokenResponse<PelajarProfileResponse>>, ValidationProblem, ProblemHttpResult>> RegisterAsync(
        RegisterRequest request,
        IAuthService authService,
        CancellationToken cancellationToken)
    {
        ServiceResult<AuthTokenResponse<PelajarProfileResponse>> result =
            await authService.RegisterAsync(request, cancellationToken);

        if (!result.IsSuccess)
        {
            return result.ErrorType == ResultErrorType.Conflict
                ? TypedResults.Problem(
                    statusCode: StatusCodes.Status409Conflict,
                    title: "Konflik data",
                    detail: result.ErrorMessage)
                : TypedResults.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["register"] = [result.ErrorMessage!]
                });
        }

        return TypedResults.Created((string?)null, result.Value!);
    }

    private static async Task<Results<Ok<AuthTokenResponse<PelajarProfileResponse>>, ProblemHttpResult>> LoginAsync(
        LoginRequest request,
        IAuthService authService,
        CancellationToken cancellationToken)
    {
        ServiceResult<AuthTokenResponse<PelajarProfileResponse>> result =
            await authService.LoginAsync(request, cancellationToken);

        if (!result.IsSuccess)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Pengesahan gagal",
                detail: result.ErrorMessage);
        }

        return TypedResults.Ok(result.Value!);
    }
}
