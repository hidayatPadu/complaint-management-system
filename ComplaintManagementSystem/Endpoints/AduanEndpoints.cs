using System.Security.Claims;
using ComplaintManagementSystem.Configuration;
using ComplaintManagementSystem.Extensions;
using ComplaintManagementSystem.Interfaces;
using ComplaintManagementSystem.Models.Aduan;
using ComplaintManagementSystem.Models.Common;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace ComplaintManagementSystem.Endpoints;

public static class AduanEndpoints
{
    private const long MaxCreateRequestBytes = 6 * 1024 * 1024;

    public static void MapAduanEndpoints(this WebApplication app)
    {
        RouteGroupBuilder group = app
            .MapGroup("/api/student/aduan")
            .RequireAuthorization(AppPolicies.PelajarSah)
            .RequireRateLimiting(AppPolicies.ApiGeneralRateLimit);

        // DisableAntiforgery selamat di sini kerana API guna JWT Bearer (stateless), bukan cookie.
        group.MapPost("/", CreateAduanAsync)
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(MaxCreateRequestBytes));

        group.MapGet("/", GetMyAduanAsync);
        group.MapGet("/{idRujukan}", GetAduanByIdRujukanAsync);
        group.MapGet("/{idRujukan}/gambar", GetAduanGambarAsync);
    }

    private static async Task<Results<Created<AduanResponse>, ValidationProblem, UnauthorizedHttpResult>> CreateAduanAsync(
        [FromForm] string? description,
        IFormFile? gambar,
        ClaimsPrincipal user,
        IAduanService aduanService,
        CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out Guid pelajarId))
        {
            return TypedResults.Unauthorized();
        }

        await using Stream? gambarStream = gambar?.OpenReadStream();
        ImageUploadInput? imageInput = gambar is not null && gambarStream is not null
            ? new ImageUploadInput(gambarStream, gambar.Length)
            : null;

        ServiceResult<AduanResponse> result = await aduanService.CreateAsync(
            pelajarId,
            description,
            imageInput,
            cancellationToken);

        if (!result.IsSuccess)
        {
            return result.ErrorType == ResultErrorType.Unauthorized
                ? TypedResults.Unauthorized()
                : TypedResults.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["aduan"] = [result.ErrorMessage!]
                });
        }

        AduanResponse created = result.Value!;
        return TypedResults.Created($"/api/student/aduan/{created.IdRujukan}", created);
    }

    private static async Task<Results<Ok<PagedResponse<AduanResponse>>, ValidationProblem, UnauthorizedHttpResult>> GetMyAduanAsync(
        ClaimsPrincipal user,
        IAduanService aduanService,
        int page = 1,
        int pageSize = 20,
        string? status = null,
        CancellationToken cancellationToken = default)
    {
        if (!user.TryGetUserId(out Guid pelajarId))
        {
            return TypedResults.Unauthorized();
        }

        ServiceResult<PagedResponse<AduanResponse>> result = await aduanService.GetByPelajarAsync(
            pelajarId,
            page,
            pageSize,
            status,
            cancellationToken);

        if (!result.IsSuccess)
        {
            return result.ErrorType == ResultErrorType.Unauthorized
                ? TypedResults.Unauthorized()
                : TypedResults.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["status"] = [result.ErrorMessage!]
                });
        }

        return TypedResults.Ok(result.Value!);
    }

    private static async Task<Results<Ok<AduanResponse>, NotFound, UnauthorizedHttpResult>> GetAduanByIdRujukanAsync(
        string idRujukan,
        ClaimsPrincipal user,
        IAduanService aduanService,
        CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out Guid pelajarId))
        {
            return TypedResults.Unauthorized();
        }

        ServiceResult<AduanResponse> result = await aduanService.GetByIdRujukanAsync(
            pelajarId,
            idRujukan,
            cancellationToken);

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
        if (!user.TryGetUserId(out Guid pelajarId))
        {
            return TypedResults.Unauthorized();
        }

        ServiceResult<AduanImageResult> result = await aduanService.OpenGambarAsync(
            pelajarId,
            idRujukan,
            cancellationToken);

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
}
