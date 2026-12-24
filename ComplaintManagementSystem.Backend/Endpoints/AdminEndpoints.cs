using System.Security.Claims;
using ComplaintManagementSystem.Backend.Configuration;
using ComplaintManagementSystem.Backend.Extensions;
using ComplaintManagementSystem.Backend.Interfaces;
using ComplaintManagementSystem.Backend.Models.Admin;
using ComplaintManagementSystem.Backend.Models.Aduan;
using ComplaintManagementSystem.Backend.Models.Auth;
using ComplaintManagementSystem.Backend.Models.Common;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace ComplaintManagementSystem.Backend.Endpoints;

public static class AdminEndpoints
{
    private const long MaxJsonRequestBytes = 16 * 1024;

    public static void MapAdminEndpoints(this WebApplication app)
    {
        app.MapPost("/api/admin/login", LoginAsync)
            .AllowAnonymous()
            .RequireRateLimiting(AppPolicies.AuthLoginRateLimit)
            .WithMetadata(new RequestSizeLimitAttribute(MaxJsonRequestBytes));

        RouteGroupBuilder studentGroup = app
            .MapGroup("/api/admin/students")
            .RequireAuthorization(AppPolicies.AdminSah)
            .RequireRateLimiting(AppPolicies.ApiGeneralRateLimit);

        studentGroup.MapGet("/", GetPelajarListAsync);
        studentGroup.MapGet("/cursor", GetPelajarCursorListAsync);

        studentGroup.MapPatch("/{id:guid}/status", UpdatePelajarStatusAsync)
            .WithMetadata(new RequestSizeLimitAttribute(MaxJsonRequestBytes));

        RouteGroupBuilder aduanGroup = app
            .MapGroup("/api/admin/aduan")
            .RequireAuthorization(AppPolicies.AdminSah)
            .RequireRateLimiting(AppPolicies.ApiGeneralRateLimit);

        aduanGroup.MapGet("/", GetAllAduanAsync);
        aduanGroup.MapGet("/cursor", GetAllAduanCursorAsync);
        aduanGroup.MapGet("/{idRujukan}", GetAduanByIdRujukanAsync);
        aduanGroup.MapGet("/{idRujukan}/gambar", GetAduanGambarAsync);

        aduanGroup.MapPatch("/{idRujukan}/status", UpdateAduanStatusAsync)
            .WithMetadata(new RequestSizeLimitAttribute(MaxJsonRequestBytes));
    }

    private static async Task<Results<Ok<AuthTokenResponse<AdminProfileResponse>>, ProblemHttpResult>> LoginAsync(
        AdminLoginRequest request,
        IAdminService adminService,
        CancellationToken cancellationToken)
    {
        ServiceResult<AuthTokenResponse<AdminProfileResponse>> result =
            await adminService.LoginAsync(request, cancellationToken);

        if (!result.IsSuccess)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Pengesahan gagal",
                detail: result.ErrorMessage);
        }

        return TypedResults.Ok(result.Value!);
    }

    private static async Task<Results<Ok<PagedResponse<AdminPelajarResponse>>, UnauthorizedHttpResult>> GetPelajarListAsync(
        ClaimsPrincipal user,
        IAdminService adminService,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (!user.TryGetUserId(out Guid adminId))
        {
            return TypedResults.Unauthorized();
        }

        ServiceResult<PagedResponse<AdminPelajarResponse>> result =
            await adminService.GetPelajarListAsync(adminId, page, pageSize, cancellationToken);

        return result.IsSuccess
            ? TypedResults.Ok(result.Value!)
            : TypedResults.Unauthorized();
    }

    private static async Task<Results<Ok<CursorPagedResponse<AdminPelajarResponse>>, ValidationProblem, UnauthorizedHttpResult>> GetPelajarCursorListAsync(
        ClaimsPrincipal user,
        IAdminService adminService,
        string? cursor = null,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (!user.TryGetUserId(out Guid adminId))
        {
            return TypedResults.Unauthorized();
        }

        ServiceResult<CursorPagedResponse<AdminPelajarResponse>> result =
            await adminService.GetPelajarCursorListAsync(adminId, cursor, pageSize, cancellationToken);

        if (result.IsSuccess)
        {
            return TypedResults.Ok(result.Value!);
        }

        return result.ErrorType == ResultErrorType.Unauthorized
            ? TypedResults.Unauthorized()
            : TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [result.ErrorField ?? "cursor"] = [result.ErrorMessage!]
            });
    }

    private static async Task<Results<Ok<AdminPelajarResponse>, ValidationProblem, NotFound, ProblemHttpResult, UnauthorizedHttpResult>> UpdatePelajarStatusAsync(
        Guid id,
        UpdatePelajarStatusRequest request,
        ClaimsPrincipal user,
        IAdminService adminService,
        CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out Guid adminId))
        {
            return TypedResults.Unauthorized();
        }

        ServiceResult<AdminPelajarResponse> result = await adminService.UpdatePelajarStatusAsync(
            adminId,
            id,
            request,
            cancellationToken);

        if (result.IsSuccess)
        {
            return TypedResults.Ok(result.Value!);
        }

        return result.ErrorType switch
        {
            ResultErrorType.Unauthorized => TypedResults.Unauthorized(),
            ResultErrorType.Conflict => TypedResults.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Konflik data",
                detail: result.ErrorMessage),
            ResultErrorType.Validation => TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [result.ErrorField ?? "rowVersion"] = [result.ErrorMessage!]
            }),
            _ => TypedResults.NotFound()
        };
    }

    private static async Task<Results<Ok<PagedResponse<AdminAduanResponse>>, ValidationProblem, UnauthorizedHttpResult>> GetAllAduanAsync(
        ClaimsPrincipal user,
        IAduanService aduanService,
        int page = 1,
        int pageSize = 20,
        string? status = null,
        CancellationToken cancellationToken = default)
    {
        if (!user.TryGetUserId(out Guid adminId))
        {
            return TypedResults.Unauthorized();
        }

        ServiceResult<PagedResponse<AdminAduanResponse>> result =
            await aduanService.GetAllForAdminAsync(adminId, page, pageSize, status, cancellationToken);

        if (result.IsSuccess)
        {
            return TypedResults.Ok(result.Value!);
        }

        return result.ErrorType == ResultErrorType.Unauthorized
            ? TypedResults.Unauthorized()
            : TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [result.ErrorField ?? "status"] = [result.ErrorMessage!]
            });
    }

    private static async Task<Results<Ok<CursorPagedResponse<AdminAduanResponse>>, ValidationProblem, UnauthorizedHttpResult>> GetAllAduanCursorAsync(
        ClaimsPrincipal user,
        IAduanService aduanService,
        string? cursor = null,
        int pageSize = 20,
        string? status = null,
        CancellationToken cancellationToken = default)
    {
        if (!user.TryGetUserId(out Guid adminId))
        {
            return TypedResults.Unauthorized();
        }

        ServiceResult<CursorPagedResponse<AdminAduanResponse>> result =
            await aduanService.GetAllForAdminCursorAsync(adminId, cursor, pageSize, status, cancellationToken);

        if (result.IsSuccess)
        {
            return TypedResults.Ok(result.Value!);
        }

        return result.ErrorType == ResultErrorType.Unauthorized
            ? TypedResults.Unauthorized()
            : TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [result.ErrorField ?? "cursor"] = [result.ErrorMessage!]
            });
    }

    private static async Task<Results<Ok<AdminAduanResponse>, NotFound, UnauthorizedHttpResult>> GetAduanByIdRujukanAsync(
        string idRujukan,
        ClaimsPrincipal user,
        IAduanService aduanService,
        CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out Guid adminId))
        {
            return TypedResults.Unauthorized();
        }

        ServiceResult<AdminAduanResponse> result =
            await aduanService.GetByIdRujukanForAdminAsync(adminId, idRujukan, cancellationToken);

        if (result.IsSuccess)
        {
            return TypedResults.Ok(result.Value!);
        }

        return result.ErrorType == ResultErrorType.Unauthorized
            ? TypedResults.Unauthorized()
            : TypedResults.NotFound();
    }

    private static async Task<Results<FileStreamHttpResult, NotFound, UnauthorizedHttpResult, StatusCodeHttpResult>> GetAduanGambarAsync(
        string idRujukan,
        ClaimsPrincipal user,
        HttpContext httpContext,
        IAduanService aduanService,
        CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out Guid adminId))
        {
            return TypedResults.Unauthorized();
        }

        ServiceResult<AduanImageResult> result =
            await aduanService.OpenGambarForAdminAsync(adminId, idRujukan, cancellationToken);

        if (!result.IsSuccess)
        {
            if (result.ErrorType == ResultErrorType.Unauthorized)
            {
                return TypedResults.Unauthorized();
            }

            if (result.ErrorType == ResultErrorType.ServiceUnavailable)
            {
                httpContext.Response.Headers.RetryAfter = "5";
                return TypedResults.StatusCode(StatusCodes.Status503ServiceUnavailable);
            }

            return TypedResults.NotFound();
        }

        httpContext.Response.Headers.XContentTypeOptions = "nosniff";
        httpContext.Response.Headers.CacheControl = "private, no-store";

        AduanImageResult image = result.Value!;
        return TypedResults.File(image.Content, contentType: image.ContentType);
    }

    private static async Task<Results<Ok<AdminAduanResponse>, ValidationProblem, NotFound, ProblemHttpResult, UnauthorizedHttpResult>> UpdateAduanStatusAsync(
        string idRujukan,
        UpdateAduanStatusRequest request,
        ClaimsPrincipal user,
        IAduanService aduanService,
        CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out Guid adminId))
        {
            return TypedResults.Unauthorized();
        }

        ServiceResult<AdminAduanResponse> result =
            await aduanService.UpdateStatusAsync(adminId, idRujukan, request, cancellationToken);

        if (result.IsSuccess)
        {
            return TypedResults.Ok(result.Value!);
        }

        return result.ErrorType switch
        {
            ResultErrorType.Unauthorized => TypedResults.Unauthorized(),
            ResultErrorType.NotFound => TypedResults.NotFound(),
            ResultErrorType.Conflict => TypedResults.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Konflik data",
                detail: result.ErrorMessage),
            _ => TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [result.ErrorField ?? "aduan"] = [result.ErrorMessage!]
            })
        };
    }
}
