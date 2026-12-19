using System.Security.Claims;
using ComplaintManagementSystem.Interfaces;
using ComplaintManagementSystem.Models;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ComplaintManagementSystem.Endpoints;

public static class AduanEndpoints
{
    private const long MaxCreateRequestBytes = 6 * 1024 * 1024;

    public static void MapAduanEndpoints(this WebApplication app)
    {
        RouteGroupBuilder group = app
            .MapGroup("/api/aduan")
            .RequireAuthorization();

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
        if (!TryGetPelajarId(user, out Guid pelajarId))
        {
            return TypedResults.Unauthorized();
        }

        await using Stream? gambarStream = gambar?.OpenReadStream();
        ImageUploadInput? imageInput = gambar is not null && gambarStream is not null
            ? new ImageUploadInput(gambarStream, gambar.Length)
            : null;

        CreateAduanResult result = await aduanService.CreateAsync(
            pelajarId,
            description,
            imageInput,
            cancellationToken);

        if (!result.IsSuccess)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["aduan"] = [result.ErrorMessage!]
            });
        }

        AduanResponse created = result.Aduan!;
        return TypedResults.Created($"/api/aduan/{created.IdRujukan}", created);
    }

    private static async Task<Results<Ok<PagedResponse<AduanResponse>>, UnauthorizedHttpResult>> GetMyAduanAsync(
        ClaimsPrincipal user,
        IAduanService aduanService,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetPelajarId(user, out Guid pelajarId))
        {
            return TypedResults.Unauthorized();
        }

        PagedResponse<AduanResponse> response = await aduanService.GetByPelajarAsync(
            pelajarId,
            page,
            pageSize,
            cancellationToken);

        return TypedResults.Ok(response);
    }

    private static async Task<Results<Ok<AduanResponse>, NotFound, UnauthorizedHttpResult>> GetAduanByIdRujukanAsync(
        string idRujukan,
        ClaimsPrincipal user,
        IAduanService aduanService,
        CancellationToken cancellationToken)
    {
        if (!TryGetPelajarId(user, out Guid pelajarId))
        {
            return TypedResults.Unauthorized();
        }

        AduanResponse? aduan = await aduanService.GetByIdRujukanAsync(
            pelajarId,
            idRujukan,
            cancellationToken);

        return aduan is not null
            ? TypedResults.Ok(aduan)
            : TypedResults.NotFound();
    }

    private static async Task<Results<FileStreamHttpResult, NotFound, UnauthorizedHttpResult>> GetAduanGambarAsync(
        string idRujukan,
        ClaimsPrincipal user,
        HttpContext httpContext,
        IAduanService aduanService,
        CancellationToken cancellationToken)
    {
        if (!TryGetPelajarId(user, out Guid pelajarId))
        {
            return TypedResults.Unauthorized();
        }

        AduanImageResult? image = await aduanService.OpenGambarAsync(
            pelajarId,
            idRujukan,
            cancellationToken);

        if (image is null)
        {
            return TypedResults.NotFound();
        }

        httpContext.Response.Headers.XContentTypeOptions = "nosniff";
        httpContext.Response.Headers.CacheControl = "private, no-store";

        return TypedResults.File(image.Content, contentType: image.ContentType);
    }

    private static bool TryGetPelajarId(ClaimsPrincipal user, out Guid pelajarId)
    {
        string? subjectClaim = user.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return Guid.TryParse(subjectClaim, out pelajarId) && pelajarId != Guid.Empty;
    }
}

