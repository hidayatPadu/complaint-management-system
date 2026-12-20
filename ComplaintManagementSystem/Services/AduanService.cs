using System.Globalization;
using System.Security.Cryptography;
using ComplaintManagementSystem.Data;
using ComplaintManagementSystem.Data.Entities;
using ComplaintManagementSystem.Interfaces;
using ComplaintManagementSystem.Models.Admin;
using ComplaintManagementSystem.Models.Aduan;
using ComplaintManagementSystem.Models.Common;
using Microsoft.EntityFrameworkCore;

namespace ComplaintManagementSystem.Services;

public sealed class AduanService : IAduanService
{
    private const int MaxDescriptionLength = 2000;
    private const int MaxCatatanAdminLength = 1000;
    private const int MaxPageSize = 50;
    private const int ReferenceCodeRandomLength = 8;
    private const string ReferenceCodeAlphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const string AdminUnauthorizedMessage = "Akaun admin tidak sah atau tidak aktif.";
    private const string PelajarUnauthorizedMessage = "Akaun pelajar tidak sah atau tidak aktif.";
    private const string InvalidStatusMessage = "Status aduan tidak sah. Nilai dibenarkan: Baru, DalamProses, Selesai, Ditolak.";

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

    public async Task<ServiceResult<AduanResponse>> CreateAsync(
        Guid pelajarId,
        string? description,
        ImageUploadInput? gambar,
        CancellationToken cancellationToken = default)
    {
        if (!await IsPelajarActiveAsync(pelajarId, cancellationToken))
        {
            return ServiceResult<AduanResponse>.Unauthorized(PelajarUnauthorizedMessage);
        }

        string? validationError = ValidateText(
            description,
            MaxDescriptionLength,
            "Penerangan aduan (description)",
            isRequired: true,
            out string trimmedDescription);

        if (validationError is not null)
        {
            return ServiceResult<AduanResponse>.Validation(validationError);
        }

        string? storedGambarPath = null;
        string? storedGambarContentType = null;

        if (gambar is not null)
        {
            ServiceResult<StoredImage> saveResult = await _fileStorageService.SaveImageAsync(
                gambar.Content,
                gambar.Length,
                cancellationToken);

            if (!saveResult.IsSuccess)
            {
                return ServiceResult<AduanResponse>.Validation(saveResult.ErrorMessage!);
            }

            storedGambarPath = saveResult.Value!.StorageKey;
            storedGambarContentType = saveResult.Value.ContentType;
        }

        DateTimeOffset nowOffsetUtc = _timeProvider.GetUtcNow();
        DateTime nowUtc = nowOffsetUtc.UtcDateTime;

        AduanPelajar entity = new()
        {
            Id = Guid.CreateVersion7(nowOffsetUtc),
            IdRujukan = GenerateIdRujukan(nowUtc.Year),
            PelajarId = pelajarId,
            Description = trimmedDescription,
            Status = StatusAduan.Baru,
            CatatanAdmin = null,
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

        return ServiceResult<AduanResponse>.Success(MapToStudentResponse(entity));
    }

    public async Task<ServiceResult<PagedResponse<AduanResponse>>> GetByPelajarAsync(
        Guid pelajarId,
        int page,
        int pageSize,
        string? status = null,
        CancellationToken cancellationToken = default)
    {
        if (!await IsPelajarActiveAsync(pelajarId, cancellationToken))
        {
            return ServiceResult<PagedResponse<AduanResponse>>.Unauthorized(PelajarUnauthorizedMessage);
        }

        if (!TryParseStatusFilter(status, out StatusAduan? statusFilter))
        {
            return ServiceResult<PagedResponse<AduanResponse>>.Validation(InvalidStatusMessage);
        }

        int normalizedPage = Math.Max(1, page);
        int normalizedPageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        IQueryable<AduanPelajar> query = _dbContext.AduanPelajar
            .AsNoTracking()
            .Where(aduan => aduan.PelajarId == pelajarId);

        if (statusFilter.HasValue)
        {
            query = query.Where(aduan => aduan.Status == statusFilter.Value);
        }

        int totalCount = await query.CountAsync(cancellationToken);

        var rows = await query
            .OrderByDescending(aduan => aduan.CreatedAtUtc)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .Select(aduan => new
            {
                aduan.Id,
                aduan.IdRujukan,
                aduan.PelajarId,
                aduan.Description,
                aduan.Status,
                aduan.CatatanAdmin,
                AdaGambar = aduan.GambarPath != null,
                aduan.CreatedAtUtc,
                aduan.UpdatedAtUtc
            })
            .ToListAsync(cancellationToken);

        // Tukar enum Status kepada string dalam memori (bukan dalam SQL query).
        List<AduanResponse> items = rows
            .Select(row => new AduanResponse(
                row.Id,
                row.IdRujukan,
                row.PelajarId,
                row.Description,
                row.Status.ToString(),
                row.CatatanAdmin,
                row.AdaGambar,
                row.AdaGambar ? $"/api/student/aduan/{row.IdRujukan}/gambar" : null,
                row.CreatedAtUtc,
                row.UpdatedAtUtc))
            .ToList();

        return ServiceResult<PagedResponse<AduanResponse>>.Success(
            new PagedResponse<AduanResponse>(items, normalizedPage, normalizedPageSize, totalCount));
    }

    public async Task<ServiceResult<AduanResponse>> GetByIdRujukanAsync(
        Guid pelajarId,
        string idRujukan,
        CancellationToken cancellationToken = default)
    {
        if (!await IsPelajarActiveAsync(pelajarId, cancellationToken))
        {
            return ServiceResult<AduanResponse>.Unauthorized(PelajarUnauthorizedMessage);
        }

        string normalizedIdRujukan = idRujukan.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(normalizedIdRujukan))
        {
            return ServiceResult<AduanResponse>.NotFound("Aduan tidak dijumpai.");
        }

        var row = await _dbContext.AduanPelajar
            .AsNoTracking()
            .Where(aduan => aduan.PelajarId == pelajarId && aduan.IdRujukan == normalizedIdRujukan)
            .Select(aduan => new
            {
                aduan.Id,
                aduan.IdRujukan,
                aduan.PelajarId,
                aduan.Description,
                aduan.Status,
                aduan.CatatanAdmin,
                AdaGambar = aduan.GambarPath != null,
                aduan.CreatedAtUtc,
                aduan.UpdatedAtUtc
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return ServiceResult<AduanResponse>.NotFound("Aduan tidak dijumpai.");
        }

        return ServiceResult<AduanResponse>.Success(
            new AduanResponse(
                row.Id,
                row.IdRujukan,
                row.PelajarId,
                row.Description,
                row.Status.ToString(),
                row.CatatanAdmin,
                row.AdaGambar,
                row.AdaGambar ? $"/api/student/aduan/{row.IdRujukan}/gambar" : null,
                row.CreatedAtUtc,
                row.UpdatedAtUtc));
    }

    public async Task<ServiceResult<AduanImageResult>> OpenGambarAsync(
        Guid pelajarId,
        string idRujukan,
        CancellationToken cancellationToken = default)
    {
        if (!await IsPelajarActiveAsync(pelajarId, cancellationToken))
        {
            return ServiceResult<AduanImageResult>.Unauthorized(PelajarUnauthorizedMessage);
        }

        string normalizedIdRujukan = idRujukan.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(normalizedIdRujukan))
        {
            return ServiceResult<AduanImageResult>.NotFound("Gambar aduan tidak dijumpai.");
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
            return ServiceResult<AduanImageResult>.NotFound("Gambar aduan tidak dijumpai.");
        }

        AduanImageResult? image = await OpenImageStreamAsync(
            normalizedIdRujukan,
            gambarMetadata.GambarPath!,
            gambarMetadata.GambarContentType!,
            cancellationToken);

        return image is not null
            ? ServiceResult<AduanImageResult>.Success(image)
            : ServiceResult<AduanImageResult>.NotFound("Gambar aduan tidak dijumpai.");
    }

    public async Task<ServiceResult<PagedResponse<AdminAduanResponse>>> GetAllForAdminAsync(
        Guid adminId,
        int page,
        int pageSize,
        string? status = null,
        CancellationToken cancellationToken = default)
    {
        if (!await IsAdminActiveAsync(adminId, cancellationToken))
        {
            return ServiceResult<PagedResponse<AdminAduanResponse>>.Unauthorized(AdminUnauthorizedMessage);
        }

        if (!TryParseStatusFilter(status, out StatusAduan? statusFilter))
        {
            return ServiceResult<PagedResponse<AdminAduanResponse>>.Validation(InvalidStatusMessage);
        }

        int normalizedPage = Math.Max(1, page);
        int normalizedPageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        IQueryable<AduanPelajar> query = _dbContext.AduanPelajar.AsNoTracking();

        if (statusFilter.HasValue)
        {
            query = query.Where(aduan => aduan.Status == statusFilter.Value);
        }

        int totalCount = await query.CountAsync(cancellationToken);

        var rows = await query
            .OrderByDescending(aduan => aduan.CreatedAtUtc)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .Select(aduan => new
            {
                aduan.Id,
                aduan.IdRujukan,
                aduan.PelajarId,
                PelajarNoMatrik = aduan.Pelajar.NoMatrik,
                PelajarNama = aduan.Pelajar.Nama,
                aduan.Description,
                aduan.Status,
                aduan.CatatanAdmin,
                AdaGambar = aduan.GambarPath != null,
                aduan.CreatedAtUtc,
                aduan.UpdatedAtUtc,
                aduan.RowVersion
            })
            .ToListAsync(cancellationToken);

        List<AdminAduanResponse> items = rows
            .Select(row => new AdminAduanResponse(
                row.Id,
                row.IdRujukan,
                row.PelajarId,
                row.PelajarNoMatrik,
                row.PelajarNama,
                row.Description,
                row.Status.ToString(),
                row.CatatanAdmin,
                row.AdaGambar,
                row.AdaGambar ? $"/api/admin/aduan/{row.IdRujukan}/gambar" : null,
                row.CreatedAtUtc,
                row.UpdatedAtUtc,
                RowVersionToken.Encode(row.RowVersion)))
            .ToList();

        return ServiceResult<PagedResponse<AdminAduanResponse>>.Success(
            new PagedResponse<AdminAduanResponse>(items, normalizedPage, normalizedPageSize, totalCount));
    }

    public async Task<ServiceResult<AdminAduanResponse>> GetByIdRujukanForAdminAsync(
        Guid adminId,
        string idRujukan,
        CancellationToken cancellationToken = default)
    {
        if (!await IsAdminActiveAsync(adminId, cancellationToken))
        {
            return ServiceResult<AdminAduanResponse>.Unauthorized(AdminUnauthorizedMessage);
        }

        string normalizedIdRujukan = idRujukan.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(normalizedIdRujukan))
        {
            return ServiceResult<AdminAduanResponse>.NotFound("Aduan tidak dijumpai.");
        }

        var row = await _dbContext.AduanPelajar
            .AsNoTracking()
            .Where(aduan => aduan.IdRujukan == normalizedIdRujukan)
            .Select(aduan => new
            {
                aduan.Id,
                aduan.IdRujukan,
                aduan.PelajarId,
                PelajarNoMatrik = aduan.Pelajar.NoMatrik,
                PelajarNama = aduan.Pelajar.Nama,
                aduan.Description,
                aduan.Status,
                aduan.CatatanAdmin,
                AdaGambar = aduan.GambarPath != null,
                aduan.CreatedAtUtc,
                aduan.UpdatedAtUtc,
                aduan.RowVersion
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return ServiceResult<AdminAduanResponse>.NotFound("Aduan tidak dijumpai.");
        }

        return ServiceResult<AdminAduanResponse>.Success(
            new AdminAduanResponse(
                row.Id,
                row.IdRujukan,
                row.PelajarId,
                row.PelajarNoMatrik,
                row.PelajarNama,
                row.Description,
                row.Status.ToString(),
                row.CatatanAdmin,
                row.AdaGambar,
                row.AdaGambar ? $"/api/admin/aduan/{row.IdRujukan}/gambar" : null,
                row.CreatedAtUtc,
                row.UpdatedAtUtc,
                RowVersionToken.Encode(row.RowVersion)));
    }

    public async Task<ServiceResult<AduanImageResult>> OpenGambarForAdminAsync(
        Guid adminId,
        string idRujukan,
        CancellationToken cancellationToken = default)
    {
        if (!await IsAdminActiveAsync(adminId, cancellationToken))
        {
            return ServiceResult<AduanImageResult>.Unauthorized(AdminUnauthorizedMessage);
        }

        string normalizedIdRujukan = idRujukan.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(normalizedIdRujukan))
        {
            return ServiceResult<AduanImageResult>.NotFound("Gambar aduan tidak dijumpai.");
        }

        var gambarMetadata = await _dbContext.AduanPelajar
            .AsNoTracking()
            .Where(aduan =>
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
            return ServiceResult<AduanImageResult>.NotFound("Gambar aduan tidak dijumpai.");
        }

        AduanImageResult? image = await OpenImageStreamAsync(
            normalizedIdRujukan,
            gambarMetadata.GambarPath!,
            gambarMetadata.GambarContentType!,
            cancellationToken);

        return image is not null
            ? ServiceResult<AduanImageResult>.Success(image)
            : ServiceResult<AduanImageResult>.NotFound("Gambar aduan tidak dijumpai.");
    }

    public async Task<ServiceResult<AdminAduanResponse>> UpdateStatusAsync(
        Guid adminId,
        string idRujukan,
        UpdateAduanStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!await IsAdminActiveAsync(adminId, cancellationToken))
        {
            return ServiceResult<AdminAduanResponse>.Unauthorized(AdminUnauthorizedMessage);
        }

        if (!TryParseRequiredStatus(request.Status, out StatusAduan newStatus))
        {
            return ServiceResult<AdminAduanResponse>.Validation(InvalidStatusMessage);
        }

        string? noteError = ValidateText(
            request.CatatanAdmin,
            MaxCatatanAdminLength,
            "Catatan admin",
            isRequired: false,
            out string trimmedNote);

        if (noteError is not null)
        {
            return ServiceResult<AdminAduanResponse>.Validation(noteError);
        }

        if (!RowVersionToken.TryDecode(request.RowVersion, out byte[] expectedRowVersion))
        {
            return ServiceResult<AdminAduanResponse>.Validation("Format RowVersion tidak sah.");
        }

        string normalizedIdRujukan = idRujukan.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(normalizedIdRujukan))
        {
            return ServiceResult<AdminAduanResponse>.NotFound("Aduan tidak dijumpai.");
        }

        AduanPelajar? entity = await _dbContext.AduanPelajar
            .Include(aduan => aduan.Pelajar)
            .FirstOrDefaultAsync(aduan => aduan.IdRujukan == normalizedIdRujukan, cancellationToken);

        if (entity is null)
        {
            return ServiceResult<AdminAduanResponse>.NotFound("Aduan tidak dijumpai.");
        }

        if (!entity.RowVersion.AsSpan().SequenceEqual(expectedRowVersion))
        {
            return ServiceResult<AdminAduanResponse>.Conflict(
                "Aduan telah diubah oleh permintaan lain. Sila muat semula data dan cuba semula.");
        }

        _dbContext.Entry(entity).Property(aduan => aduan.RowVersion).OriginalValue = expectedRowVersion;
        entity.Status = newStatus;
        entity.CatatanAdmin = string.IsNullOrEmpty(trimmedNote) ? null : trimmedNote;
        entity.UpdatedAtUtc = _timeProvider.GetUtcNow().UtcDateTime;

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceResult<AdminAduanResponse>.Conflict(
                "Aduan telah diubah oleh permintaan lain. Sila muat semula data dan cuba semula.");
        }

        _logger.LogInformation(
            "Admin {AdminId} mengemas kini status aduan {IdRujukan} kepada {Status}.",
            adminId,
            entity.IdRujukan,
            newStatus);

        bool adaGambar = entity.GambarPath is not null;
        return ServiceResult<AdminAduanResponse>.Success(
            new AdminAduanResponse(
                entity.Id,
                entity.IdRujukan,
                entity.PelajarId,
                entity.Pelajar.NoMatrik,
                entity.Pelajar.Nama,
                entity.Description,
                entity.Status.ToString(),
                entity.CatatanAdmin,
                adaGambar,
                adaGambar ? $"/api/admin/aduan/{entity.IdRujukan}/gambar" : null,
                entity.CreatedAtUtc,
                entity.UpdatedAtUtc,
                RowVersionToken.Encode(entity.RowVersion)));
    }

    private Task<bool> IsAdminActiveAsync(Guid adminId, CancellationToken cancellationToken)
    {
        return _dbContext.Admin
            .AsNoTracking()
            .AnyAsync(admin => admin.Id == adminId && admin.IsActive, cancellationToken);
    }

    private Task<bool> IsPelajarActiveAsync(Guid pelajarId, CancellationToken cancellationToken)
    {
        return _dbContext.Pelajar
            .AsNoTracking()
            .AnyAsync(pelajar => pelajar.Id == pelajarId && pelajar.IsActive, cancellationToken);
    }

    private async Task<AduanImageResult?> OpenImageStreamAsync(
        string idRujukan,
        string gambarPath,
        string gambarContentType,
        CancellationToken cancellationToken)
    {
        Stream? stream = await _fileStorageService.OpenReadAsync(gambarPath, cancellationToken);
        if (stream is null)
        {
            _logger.LogWarning(
                "Fail gambar bagi aduan {IdRujukan} tidak dijumpai di storan.",
                idRujukan);
            return null;
        }

        return new AduanImageResult(stream, gambarContentType);
    }

    private static bool TryParseStatusFilter(string? rawStatus, out StatusAduan? parsed)
    {
        parsed = null;
        if (string.IsNullOrWhiteSpace(rawStatus))
        {
            return true;
        }

        if (!TryParseRequiredStatus(rawStatus, out StatusAduan value))
        {
            return false;
        }

        parsed = value;
        return true;
    }

    private static bool TryParseRequiredStatus(string? rawStatus, out StatusAduan parsed)
    {
        parsed = default;
        string trimmed = rawStatus?.Trim() ?? string.Empty;

        // Tolak nilai nombor supaya client wajib guna nama status yang jelas.
        if (string.IsNullOrEmpty(trimmed) || int.TryParse(trimmed, out _))
        {
            return false;
        }

        return Enum.TryParse(trimmed, ignoreCase: true, out parsed) &&
               Enum.IsDefined(parsed);
    }

    private static string? ValidateText(
        string? value,
        int maxLength,
        string fieldLabel,
        bool isRequired,
        out string trimmedValue)
    {
        trimmedValue = value?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(trimmedValue))
        {
            return isRequired ? $"{fieldLabel} wajib diisi." : null;
        }

        if (trimmedValue.Length > maxLength)
        {
            return $"{fieldLabel} tidak boleh melebihi {maxLength} aksara.";
        }

        foreach (char character in trimmedValue)
        {
            bool isDisallowedControl = char.IsControl(character) && character is not ('\r' or '\n' or '\t');
            bool isFormatCharacter = char.GetUnicodeCategory(character) == UnicodeCategory.Format;

            if (isDisallowedControl || isFormatCharacter)
            {
                return $"{fieldLabel} mengandungi aksara kawalan atau halimunan yang tidak dibenarkan.";
            }
        }

        return null;
    }

    private static string GenerateIdRujukan(int year)
    {
        string randomPart = RandomNumberGenerator.GetString(ReferenceCodeAlphabet, ReferenceCodeRandomLength);
        return $"ADN-{year}-{randomPart}";
    }

    private static AduanResponse MapToStudentResponse(AduanPelajar entity)
    {
        bool adaGambar = entity.GambarPath is not null;
        string? gambarUrl = adaGambar ? $"/api/student/aduan/{entity.IdRujukan}/gambar" : null;

        return new AduanResponse(
            entity.Id,
            entity.IdRujukan,
            entity.PelajarId,
            entity.Description,
            entity.Status.ToString(),
            entity.CatatanAdmin,
            adaGambar,
            gambarUrl,
            entity.CreatedAtUtc,
            entity.UpdatedAtUtc);
    }
}
