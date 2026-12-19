using System.Security.Cryptography;
using ComplaintManagementSystem.Data;
using ComplaintManagementSystem.Data.Entities;
using ComplaintManagementSystem.Interfaces;
using ComplaintManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace ComplaintManagementSystem.Services;

public sealed class AduanService : IAduanService
{
    private const int MaxDescriptionLength = 2000;
    private const int MaxPageSize = 50;
    private const int ReferenceCodeRandomLength = 8;
    private const string ReferenceCodeAlphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";

    private readonly AppDbContext _dbContext;
    private readonly IFileStorageService _fileStorageService;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<AduanService> _logger;

    public AduanService(
        AppDbContext dbContext,
        IFileStorageService fileStorageService,
        TimeProvider timeProvider,
        ILogger<AduanService> logger)
    {
        _dbContext = dbContext;
        _fileStorageService = fileStorageService;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<CreateAduanResult> CreateAsync(
        Guid pelajarId,
        string? description,
        ImageUploadInput? gambar,
        CancellationToken cancellationToken = default)
    {
        string? validationError = ValidateDescription(description, out string trimmedDescription);
        if (validationError is not null)
        {
            return CreateAduanResult.Failure(validationError);
        }

        string? storedGambarPath = null;
        string? storedGambarContentType = null;

        if (gambar is not null)
        {
            ImageSaveResult saveResult = await _fileStorageService.SaveImageAsync(
                gambar.Content,
                gambar.Length,
                cancellationToken);

            if (!saveResult.IsSuccess)
            {
                return CreateAduanResult.Failure(saveResult.ErrorMessage!);
            }

            storedGambarPath = saveResult.StorageKey;
            storedGambarContentType = saveResult.ContentType;
        }

        DateTimeOffset nowOffsetUtc = _timeProvider.GetUtcNow();
        DateTime nowUtc = nowOffsetUtc.UtcDateTime;

        AduanPelajar entity = new()
        {
            Id = Guid.CreateVersion7(nowOffsetUtc),
            IdRujukan = GenerateIdRujukan(nowUtc.Year),
            PelajarId = pelajarId,
            Description = trimmedDescription,
            GambarPath = storedGambarPath,
            GambarContentType = storedGambarContentType,
            CreatedAtUtc = nowUtc
        };

        try
        {
            _dbContext.AduanPelajar.Add(entity);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception)
        {
            if (storedGambarPath is not null)
            {
                // Elak fail yatim (orphan file) jika simpanan ke SQL Server gagal.
                await _fileStorageService.DeleteAsync(storedGambarPath, CancellationToken.None);
            }

            _logger.LogError(exception, "Gagal menyimpan aduan baharu untuk pelajar {PelajarId}.", pelajarId);
            throw;
        }

        return CreateAduanResult.Success(MapToResponse(entity));
    }

    public async Task<PagedResponse<AduanResponse>> GetByPelajarAsync(
        Guid pelajarId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        int normalizedPage = Math.Max(1, page);
        int normalizedPageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        IQueryable<AduanPelajar> query = _dbContext.AduanPelajar
            .AsNoTracking()
            .Where(aduan => aduan.PelajarId == pelajarId);

        int totalCount = await query.CountAsync(cancellationToken);

        List<AduanResponse> items = await query
            .OrderByDescending(aduan => aduan.CreatedAtUtc)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .Select(aduan => new AduanResponse(
                aduan.Id,
                aduan.IdRujukan,
                aduan.PelajarId,
                aduan.Description,
                aduan.GambarPath != null,
                aduan.GambarPath != null ? "/api/aduan/" + aduan.IdRujukan + "/gambar" : null,
                aduan.CreatedAtUtc,
                aduan.UpdatedAtUtc))
            .ToListAsync(cancellationToken);

        return new PagedResponse<AduanResponse>(items, normalizedPage, normalizedPageSize, totalCount);
    }

    public async Task<AduanResponse?> GetByIdRujukanAsync(
        Guid pelajarId,
        string idRujukan,
        CancellationToken cancellationToken = default)
    {
        string normalizedIdRujukan = idRujukan.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(normalizedIdRujukan))
        {
            return null;
        }

        return await _dbContext.AduanPelajar
            .AsNoTracking()
            .Where(aduan => aduan.PelajarId == pelajarId && aduan.IdRujukan == normalizedIdRujukan)
            .Select(aduan => new AduanResponse(
                aduan.Id,
                aduan.IdRujukan,
                aduan.PelajarId,
                aduan.Description,
                aduan.GambarPath != null,
                aduan.GambarPath != null ? "/api/aduan/" + aduan.IdRujukan + "/gambar" : null,
                aduan.CreatedAtUtc,
                aduan.UpdatedAtUtc))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<AduanImageResult?> OpenGambarAsync(
        Guid pelajarId,
        string idRujukan,
        CancellationToken cancellationToken = default)
    {
        string normalizedIdRujukan = idRujukan.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(normalizedIdRujukan))
        {
            return null;
        }

        var gambarMetadata = await _dbContext.AduanPelajar
            .AsNoTracking()
            .Where(aduan =>
                aduan.PelajarId == pelajarId &&
                aduan.IdRujukan == normalizedIdRujukan &&
                aduan.GambarPath != null &&
                aduan.GambarContentType != null)
            .Select(aduan => new
            {
                aduan.GambarPath,
                aduan.GambarContentType
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (gambarMetadata is null)
        {
            return null;
        }

        Stream? stream = await _fileStorageService.OpenReadAsync(
            gambarMetadata.GambarPath!,
            cancellationToken);

        if (stream is null)
        {
            _logger.LogWarning(
                "Fail gambar bagi aduan {IdRujukan} tidak dijumpai di storan.",
                normalizedIdRujukan);
            return null;
        }

        return new AduanImageResult(stream, gambarMetadata.GambarContentType!);
    }

    private static string? ValidateDescription(string? description, out string trimmedDescription)
    {
        trimmedDescription = description?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(trimmedDescription))
        {
            return "Penerangan aduan (description) wajib diisi.";
        }

        if (trimmedDescription.Contains('\0'))
        {
            return "Penerangan aduan mengandungi aksara yang tidak dibenarkan.";
        }

        if (trimmedDescription.Length > MaxDescriptionLength)
        {
            return $"Penerangan aduan tidak boleh melebihi {MaxDescriptionLength} aksara.";
        }

        return null;
    }

    private static string GenerateIdRujukan(int year)
    {
        string randomPart = RandomNumberGenerator.GetString(ReferenceCodeAlphabet, ReferenceCodeRandomLength);
        return $"ADN-{year}-{randomPart}";
    }

    private static AduanResponse MapToResponse(AduanPelajar entity)
    {
        bool adaGambar = entity.GambarPath is not null;
        string? gambarUrl = adaGambar ? $"/api/aduan/{entity.IdRujukan}/gambar" : null;

        return new AduanResponse(
            entity.Id,
            entity.IdRujukan,
            entity.PelajarId,
            entity.Description,
            adaGambar,
            gambarUrl,
            entity.CreatedAtUtc,
            entity.UpdatedAtUtc);
    }
}

