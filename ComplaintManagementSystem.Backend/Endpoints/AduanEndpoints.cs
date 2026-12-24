using System.Security.Claims;
using ComplaintManagementSystem.Backend.Configuration;
using ComplaintManagementSystem.Backend.Extensions;
using ComplaintManagementSystem.Backend.Interfaces;
using ComplaintManagementSystem.Backend.Models.Aduan;
using ComplaintManagementSystem.Backend.Models.Common;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace ComplaintManagementSystem.Backend.Endpoints;

public static class AduanEndpoints
{
    public static void MapAduanEndpoints(this WebApplication app)
    {
        FileStorageOptions fileStorageOptions = app.Services
            .GetRequiredService<IOptions<FileStorageOptions>>()
            .Value;

        RouteGroupBuilder group = app
            .MapGroup("/api/student/aduan")
            .RequireAuthorization(AppPolicies.PelajarSah)
            .RequireRateLimiting(AppPolicies.ApiGeneralRateLimit);

        // DisableAntiforgery selamat di sini kerana API guna JWT Bearer (stateless), bukan cookie.
        // Polisi aduan-create menggantikan api-general khusus untuk muat naik aduan (5 req / 5 minit ikut userId).
        group.MapPost("/", CreateAduanAsync)
            .DisableAntiforgery()
            .RequireRateLimiting(AppPolicies.AduanCreateRateLimit)
            .WithMetadata(new RequestSizeLimitAttribute(fileStorageOptions.MaxMultipartRequestBytes));

        group.MapGet("/", GetMyAduanAsync);
        group.MapGet("/cursor", GetMyAduanCursorAsync);
        group.MapGet("/{idRujukan}", GetAduanByIdRujukanAsync);
        group.MapGet("/{idRujukan}/gambar", GetAduanGambarAsync);
    }

    private static async Task<Results<Created<AduanResponse>, ValidationProblem, UnauthorizedHttpResult, ProblemHttpResult, StatusCodeHttpResult>> CreateAduanAsync(
        [FromForm] string? description,
        IFormFile? gambar,
        ClaimsPrincipal user,
        HttpContext httpContext,
        IAduanService aduanService,
        CancellationToken cancellationToken)
    {
        if (!user.TryGetUserId(out Guid pelajarId))
        {
            return TypedResults.Unauthorized();
        }

        // Anggap input multipart kosong (tanpa nama fail dan 0 bait) sebagai tiada gambar (pilihan).
        bool hasUploadedFile = gambar is not null &&
                               !(gambar.Length == 0 && string.IsNullOrWhiteSpace(gambar.FileName));

        await using Stream? gambarStream = hasUploadedFile ? gambar!.OpenReadStream() : null;
        ImageUploadInput? imageInput = hasUploadedFile && gambarStream is not null
            ? new ImageUploadInput(gambarStream, gambar!.Length)
            : null;

        string? idempotencyKey = httpContext.Request.Headers["Idempotency-Key"].FirstOrDefault();

        ServiceResult<AduanResponse> result = await aduanService.CreateAsync(
            pelajarId,
            description,
            imageInput,
            idempotencyKey,
            cancellationToken);

        if (!result.IsSuccess)
        {
            if (result.ErrorType == ResultErrorType.Unauthorized)
            {
                return TypedResults.Unauthorized();
            }

            if (result.ErrorType == ResultErrorType.Conflict)
            {
                return TypedResults.Problem(
                    statusCode: StatusCodes.Status409Conflict,
                    title: "Konflik idempotency",
                    detail: result.ErrorMessage);
            }

            if (result.ErrorType == ResultErrorType.ServiceUnavailable)
            {
                httpContext.Response.Headers.RetryAfter = "5";
                return TypedResults.StatusCode(StatusCodes.Status503ServiceUnavailable);
            }

            string errorKey = result.ErrorField ?? "aduan";
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [errorKey] = [result.ErrorMessage!]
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
                    [result.ErrorField ?? "status"] = [result.ErrorMessage!]
                });
        }

        return TypedResults.Ok(result.Value!);
    }

    private static async Task<Results<Ok<CursorPagedResponse<AduanResponse>>, ValidationProblem, UnauthorizedHttpResult>> GetMyAduanCursorAsync(
        ClaimsPrincipal user,
        IAduanService aduanService,
        string? cursor = null,
        int pageSize = 20,
        string? status = null,
        CancellationToken cancellationToken = default)
    {
        if (!user.TryGetUserId(out Guid pelajarId))
        {
            return TypedResults.Unauthorized();
        }

        ServiceResult<CursorPagedResponse<AduanResponse>> result = await aduanService.GetByPelajarCursorAsync(
            pelajarId,
            cursor,
            pageSize,
            status,
            cancellationToken);

        if (!result.IsSuccess)
        {
            return result.ErrorType == ResultErrorType.Unauthorized
                ? TypedResults.Unauthorized()
                : TypedResults.ValidationProblem(new Dictionary<string, string[]>
                {
                    [result.ErrorField ?? "cursor"] = [result.ErrorMessage!]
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

    private static async Task<Results<FileStreamHttpResult, NotFound, UnauthorizedHttpResult, StatusCodeHttpResult>> GetAduanGambarAsync(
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
}
