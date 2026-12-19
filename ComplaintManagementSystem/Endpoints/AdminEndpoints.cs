using System.Security.Claims;
using ComplaintManagementSystem.Configuration;
using ComplaintManagementSystem.Extensions;
using ComplaintManagementSystem.Interfaces;
using ComplaintManagementSystem.Models.Admin;
using ComplaintManagementSystem.Models.Aduan;
using ComplaintManagementSystem.Models.Auth;
using ComplaintManagementSystem.Models.Common;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace ComplaintManagementSystem.Endpoints;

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

        studentGroup.MapPost("/", CreatePelajarAsync)
            .WithMetadata(new RequestSizeLimitAttribute(MaxJsonRequestBytes));

        studentGroup.MapGet("/", GetPelajarListAsync);

        studentGroup.MapPatch("/{id:guid}/status", UpdatePelajarStatusAsync)
            .WithMetadata(new RequestSizeLimitAttribute(MaxJsonRequestBytes));

        RouteGroupBuilder aduanGroup = app
            .MapGroup("/api/admin/aduan")
            .RequireAuthorization(AppPolicies.AdminSah)
            .RequireRateLimiting(AppPolicies.ApiGeneralRateLimit);

        aduanGroup.MapGet("/", GetAllAduanAsync);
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

    private static async Task<Results<Created<AdminPelajarResponse>, ValidationProblem, ProblemHttpResult, UnauthorizedHttpResult>> CreatePelajarAsync(
        CreatePelajarRequest request,
        ClaimsPrincipal user,
        IAdminService adminService,
        CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out Guid adminId))
        {
            return TypedResults.Unauthorized();
        }

        ServiceResult<AdminPelajarResponse> result = await adminService.CreatePelajarAsync(
            adminId,
            request,
            cancellationToken);

        if (!result.IsSuccess)
        {
            return result.ErrorType switch
            {
                ResultErrorType.Unauthorized => TypedResults.Unauthorized(),
                ResultErrorType.Conflict => TypedResults.Problem(
                    statusCode: StatusCodes.Status409Conflict,
                    title: "Konflik data",
                    detail: result.ErrorMessage),
                _ => TypedResults.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["students"] = [result.ErrorMessage!]
                })
            };
        }

        AdminPelajarResponse created = result.Value!;
        return TypedResults.Created($"/api/admin/students/{created.Id}", created);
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

    private static async Task<Results<Ok<AdminPelajarResponse>, NotFound, UnauthorizedHttpResult>> UpdatePelajarStatusAsync(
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
            request.IsActive!.Value,
            cancellationToken);

        if (result.IsSuccess)
        {
            return TypedResults.Ok(result.Value!);
        }

        return result.ErrorType == ResultErrorType.Unauthorized
            ? TypedResults.Unauthorized()
            : TypedResults.NotFound();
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
                ["status"] = [result.ErrorMessage!]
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

    private static async Task<Results<FileStreamHttpResult, NotFound, UnauthorizedHttpResult>> GetAduanGambarAsync(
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
            return result.ErrorType == ResultErrorType.Unauthorized
                ? TypedResults.Unauthorized()
                : TypedResults.NotFound();
        }

        httpContext.Response.Headers.XContentTypeOptions = "nosniff";
        httpContext.Response.Headers.CacheControl = "private, no-store";

        AduanImageResult image = result.Value!;
        return TypedResults.File(image.Content, contentType: image.ContentType);
    }

    private static async Task<Results<Ok<AdminAduanResponse>, ValidationProblem, NotFound, UnauthorizedHttpResult>> UpdateAduanStatusAsync(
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
            _ => TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["aduan"] = [result.ErrorMessage!]
            })
        };
    }
}
