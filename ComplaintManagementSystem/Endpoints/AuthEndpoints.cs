using System.Security.Claims;
using ComplaintManagementSystem.Configuration;
using ComplaintManagementSystem.Extensions;
using ComplaintManagementSystem.Interfaces;
using ComplaintManagementSystem.Models.Auth;
using ComplaintManagementSystem.Models.Common;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace ComplaintManagementSystem.Endpoints;

public static class AuthEndpoints
{
    private const long MaxLoginRequestBytes = 16 * 1024;

    public static void MapAuthEndpoints(this WebApplication app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/student");

        group.MapPost("/login", LoginAsync)
            .AllowAnonymous()
            .RequireRateLimiting(AppPolicies.AuthLoginRateLimit)
            .WithMetadata(new RequestSizeLimitAttribute(MaxLoginRequestBytes));

        group.MapGet("/me", GetCurrentPelajarAsync)
            .RequireAuthorization(AppPolicies.PelajarSah)
            .RequireRateLimiting(AppPolicies.ApiGeneralRateLimit);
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

    private static async Task<Results<Ok<PelajarProfileResponse>, UnauthorizedHttpResult>> GetCurrentPelajarAsync(
        ClaimsPrincipal user,
        IAuthService authService,
        CancellationToken cancellationToken)
    {
        if (!user.TryGetPelajarId(out Guid pelajarId))
        {
            return TypedResults.Unauthorized();
        }

        PelajarProfileResponse? profile = await authService.GetProfileAsync(pelajarId, cancellationToken);
        if (profile is null)
        {
            return TypedResults.Unauthorized();
        }

        return TypedResults.Ok(profile);
    }
}
