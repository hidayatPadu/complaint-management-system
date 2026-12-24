using System.Buffers;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using ComplaintManagementSystem.Backend.Data;
using ComplaintManagementSystem.Backend.Data.Entities;
using ComplaintManagementSystem.Backend.Data.Queries;
using ComplaintManagementSystem.Backend.Domain;
using ComplaintManagementSystem.Backend.Interfaces;
using ComplaintManagementSystem.Backend.Models.Admin;
using ComplaintManagementSystem.Backend.Models.Aduan;
using ComplaintManagementSystem.Backend.Models.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace ComplaintManagementSystem.Backend.Services;

public sealed class AduanService : IAduanService
{
    private const int MaxDescriptionLength = 2000;
    private const int MaxCatatanAdminLength = 1000;
    private const int MaxPageSize = 50;
    private const int MaxIdRujukanLength = 32;
    private const int MaxIdRujukanAttempts = 3;
    private const int ReferenceCodeRandomLength = 8;
    private const string ReferenceCodeAlphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const string AdminUnauthorizedMessage = "Akaun admin tidak sah atau tidak aktif.";
    private const string PelajarUnauthorizedMessage = "Akaun pelajar tidak sah atau tidak aktif.";
    private const string InvalidStatusMessage = "Status aduan tidak sah. Nilai dibenarkan: Baru, DalamProses, Selesai, Ditolak.";

    private readonly AppDbContext _dbContext;
    private readonly IFileStorageService _fileStorageService;
    private readonly IAccountStatusCache _accountStatusCache;
    private readonly IIdempotencyService _idempotencyService;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<AduanService> _logger;

    public AduanService(
        AppDbContext dbContext,
        IFileStorageService fileStorageService,
        IAccountStatusCache accountStatusCache,
        IIdempotencyService idempotencyService,
        TimeProvider timeProvider,
        ILogger<AduanService> logger)
    {
        _dbContext = dbContext;
        _fileStorageService = fileStorageService;
        _accountStatusCache = accountStatusCache;
        _idempotencyService = idempotencyService;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<ServiceResult<AduanResponse>> CreateAsync(
        Guid pelajarId,
        string? description,
        ImageUploadInput? gambar,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        if (!await _accountStatusCache.IsPelajarActiveAsync(_dbContext, pelajarId, cancellationToken))
        {
            return ServiceResult<AduanResponse>.Unauthorized(PelajarUnauthorizedMessage);
        }

        string? normalizedIdempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey)
            ? null
            : idempotencyKey.Trim();

        if (normalizedIdempotencyKey is not null && !_idempotencyService.IsValidKey(normalizedIdempotencyKey))
        {
            return ServiceResult<AduanResponse>.Validation(
                "Header Idempotency-Key tidak sah. Gunakan 1 hingga 128 aksara ASCII tanpa ruang.",
                errorField: "idempotencyKey");
        }

        if (normalizedIdempotencyKey is not null)
        {
            string requestFingerprint = await ComputeCreateFingerprintAsync(description, gambar, cancellationToken);
            return await _idempotencyService.ExecuteAsync(
                pelajarId,
                normalizedIdempotencyKey,
                requestFingerprint,
                executionCt => CreateCoreAsync(pelajarId, description, gambar, executionCt),
                cancellationToken);
        }

        return await CreateCoreAsync(pelajarId, description, gambar, cancellationToken);
    }

    public async Task<ServiceResult<PagedResponse<AduanResponse>>> GetByPelajarAsync(
        Guid pelajarId,
        int page,
        int pageSize,
        string? status = null,
        CancellationToken cancellationToken = default)
    {
        if (!await _accountStatusCache.IsPelajarActiveAsync(_dbContext, pelajarId, cancellationToken))
        {
            return ServiceResult<PagedResponse<AduanResponse>>.Unauthorized(PelajarUnauthorizedMessage);
        }

        if (!TryParseStatusFilter(status, out StatusAduan? statusFilter))
        {
            return ServiceResult<PagedResponse<AduanResponse>>.Validation(InvalidStatusMessage, errorField: "status");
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

        // Kira offset menggunakan long bagi menghalang integer overflow (SQL 500 OFFSET negatif).
        long offset = (long)(normalizedPage - 1) * normalizedPageSize;
        if (totalCount == 0 || offset >= totalCount)
        {
            return ServiceResult<PagedResponse<AduanResponse>>.Success(
                new PagedResponse<AduanResponse>([], normalizedPage, normalizedPageSize, totalCount));
        }

        var rows = await query
            .OrderByDescending(aduan => aduan.CreatedAtUtc)
            .ThenByDescending(aduan => aduan.Id)
            .Skip((int)offset)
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

    public async Task<ServiceResult<CursorPagedResponse<AduanResponse>>> GetByPelajarCursorAsync(
        Guid pelajarId,
        string? cursor,
        int pageSize,
        string? status = null,
        CancellationToken cancellationToken = default)
    {
        if (!await _accountStatusCache.IsPelajarActiveAsync(_dbContext, pelajarId, cancellationToken))
        {
            return ServiceResult<CursorPagedResponse<AduanResponse>>.Unauthorized(PelajarUnauthorizedMessage);
        }

        if (!TryParseStatusFilter(status, out StatusAduan? statusFilter))
        {
            return ServiceResult<CursorPagedResponse<AduanResponse>>.Validation(InvalidStatusMessage, errorField: "status");
        }

        DateTime cursorCreatedAtUtc = default;
        Guid cursorId = Guid.Empty;
        bool hasCursor = !string.IsNullOrWhiteSpace(cursor);

        if (hasCursor && !KeysetCursor.TryDecode(cursor, out cursorCreatedAtUtc, out cursorId))
        {
            return ServiceResult<CursorPagedResponse<AduanResponse>>.Validation(
                "Format cursor tidak sah.",
                errorField: "cursor");
        }

        int normalizedPageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        IQueryable<AduanPelajar> query = _dbContext.AduanPelajar
            .AsNoTracking()
            .Where(aduan => aduan.PelajarId == pelajarId);

        if (statusFilter.HasValue)
        {
            query = query.Where(aduan => aduan.Status == statusFilter.Value);
        }

        if (hasCursor)
        {
            query = query.Where(aduan =>
                aduan.CreatedAtUtc <= cursorCreatedAtUtc &&
                (aduan.CreatedAtUtc < cursorCreatedAtUtc || aduan.Id.CompareTo(cursorId) < 0));
        }

        var rows = await query
            .OrderByDescending(aduan => aduan.CreatedAtUtc)
            .ThenByDescending(aduan => aduan.Id)
            .Take(normalizedPageSize + 1)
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

        bool hasMore = rows.Count > normalizedPageSize;
        int takeCount = hasMore ? normalizedPageSize : rows.Count;

        List<AduanResponse> items = new(takeCount);
        for (int index = 0; index < takeCount; index++)
        {
            var row = rows[index];
            items.Add(new AduanResponse(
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

        string? nextCursor = hasMore && items.Count > 0
            ? KeysetCursor.Encode(items[^1].CreatedAtUtc, items[^1].Id)
            : null;

        return ServiceResult<CursorPagedResponse<AduanResponse>>.Success(
            new CursorPagedResponse<AduanResponse>(items, normalizedPageSize, nextCursor, hasMore));
    }

    public async Task<ServiceResult<AduanResponse>> GetByIdRujukanAsync(
        Guid pelajarId,
        string idRujukan,
        CancellationToken cancellationToken = default)
    {
        if (!await _accountStatusCache.IsPelajarActiveAsync(_dbContext, pelajarId, cancellationToken))
        {
            return ServiceResult<AduanResponse>.Unauthorized(PelajarUnauthorizedMessage);
        }

        if (!TryNormalizeIdRujukan(idRujukan, out string normalizedIdRujukan))
        {
            return ServiceResult<AduanResponse>.NotFound("Aduan tidak dijumpai.");
        }

        CompiledQueries.StudentAduanRow? row = await CompiledQueries.GetStudentAduanByIdRujukanAsync(
            _dbContext,
            pelajarId,
            normalizedIdRujukan,
            cancellationToken);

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
        if (!await _accountStatusCache.IsPelajarActiveAsync(_dbContext, pelajarId, cancellationToken))
        {
            return ServiceResult<AduanImageResult>.Unauthorized(PelajarUnauthorizedMessage);
        }

        if (!TryNormalizeIdRujukan(idRujukan, out string normalizedIdRujukan))
        {
            return ServiceResult<AduanImageResult>.NotFound("Gambar aduan tidak dijumpai.");
        }

        CompiledQueries.GambarMetadataRow? gambarMetadata = await CompiledQueries.GetStudentAduanGambarMetadataAsync(
            _dbContext,
            pelajarId,
            normalizedIdRujukan,
            cancellationToken);

        if (gambarMetadata is null)
        {
            return ServiceResult<AduanImageResult>.NotFound("Gambar aduan tidak dijumpai.");
        }

        return await OpenImageStreamAsync(
            normalizedIdRujukan,
            gambarMetadata.GambarPath,
            gambarMetadata.GambarContentType,
            cancellationToken);
    }

    public async Task<ServiceResult<PagedResponse<AdminAduanResponse>>> GetAllForAdminAsync(
        Guid adminId,
        int page,
        int pageSize,
        string? status = null,
        CancellationToken cancellationToken = default)
    {
        if (!await _accountStatusCache.IsAdminActiveAsync(_dbContext, adminId, cancellationToken))
        {
            return ServiceResult<PagedResponse<AdminAduanResponse>>.Unauthorized(AdminUnauthorizedMessage);
        }

        if (!TryParseStatusFilter(status, out StatusAduan? statusFilter))
        {
            return ServiceResult<PagedResponse<AdminAduanResponse>>.Validation(InvalidStatusMessage, errorField: "status");
        }

        int normalizedPage = Math.Max(1, page);
        int normalizedPageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        IQueryable<AduanPelajar> query = _dbContext.AduanPelajar.AsNoTracking();

        if (statusFilter.HasValue)
        {
            query = query.Where(aduan => aduan.Status == statusFilter.Value);
        }

        int totalCount = await query.CountAsync(cancellationToken);

        long offset = (long)(normalizedPage - 1) * normalizedPageSize;
        if (totalCount == 0 || offset >= totalCount)
        {
            return ServiceResult<PagedResponse<AdminAduanResponse>>.Success(
                new PagedResponse<AdminAduanResponse>([], normalizedPage, normalizedPageSize, totalCount));
        }

        var rows = await query
            .OrderByDescending(aduan => aduan.CreatedAtUtc)
            .ThenByDescending(aduan => aduan.Id)
            .Skip((int)offset)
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
                aduan.RowVersion,
                aduan.UpdatedByAdminId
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
                RowVersionToken.Encode(row.RowVersion),
                row.UpdatedByAdminId))
            .ToList();

        return ServiceResult<PagedResponse<AdminAduanResponse>>.Success(
            new PagedResponse<AdminAduanResponse>(items, normalizedPage, normalizedPageSize, totalCount));
    }

    public async Task<ServiceResult<CursorPagedResponse<AdminAduanResponse>>> GetAllForAdminCursorAsync(
        Guid adminId,
        string? cursor,
        int pageSize,
        string? status = null,
        CancellationToken cancellationToken = default)
    {
        if (!await _accountStatusCache.IsAdminActiveAsync(_dbContext, adminId, cancellationToken))
        {
            return ServiceResult<CursorPagedResponse<AdminAduanResponse>>.Unauthorized(AdminUnauthorizedMessage);
        }

        if (!TryParseStatusFilter(status, out StatusAduan? statusFilter))
        {
            return ServiceResult<CursorPagedResponse<AdminAduanResponse>>.Validation(InvalidStatusMessage, errorField: "status");
        }

        DateTime cursorCreatedAtUtc = default;
        Guid cursorId = Guid.Empty;
        bool hasCursor = !string.IsNullOrWhiteSpace(cursor);

        if (hasCursor && !KeysetCursor.TryDecode(cursor, out cursorCreatedAtUtc, out cursorId))
        {
            return ServiceResult<CursorPagedResponse<AdminAduanResponse>>.Validation(
                "Format cursor tidak sah.",
                errorField: "cursor");
        }

        int normalizedPageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        IQueryable<AduanPelajar> query = _dbContext.AduanPelajar.AsNoTracking();

        if (statusFilter.HasValue)
        {
            query = query.Where(aduan => aduan.Status == statusFilter.Value);
        }

        if (hasCursor)
        {
            query = query.Where(aduan =>
                aduan.CreatedAtUtc <= cursorCreatedAtUtc &&
                (aduan.CreatedAtUtc < cursorCreatedAtUtc || aduan.Id.CompareTo(cursorId) < 0));
        }

        var rows = await query
            .OrderByDescending(aduan => aduan.CreatedAtUtc)
            .ThenByDescending(aduan => aduan.Id)
            .Take(normalizedPageSize + 1)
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
                aduan.RowVersion,
                aduan.UpdatedByAdminId
            })
            .ToListAsync(cancellationToken);

        bool hasMore = rows.Count > normalizedPageSize;
        int takeCount = hasMore ? normalizedPageSize : rows.Count;

        List<AdminAduanResponse> items = new(takeCount);
        for (int index = 0; index < takeCount; index++)
        {
            var row = rows[index];
            items.Add(new AdminAduanResponse(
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
                RowVersionToken.Encode(row.RowVersion),
                row.UpdatedByAdminId));
        }

        string? nextCursor = hasMore && items.Count > 0
            ? KeysetCursor.Encode(items[^1].CreatedAtUtc, items[^1].Id)
            : null;

        return ServiceResult<CursorPagedResponse<AdminAduanResponse>>.Success(
            new CursorPagedResponse<AdminAduanResponse>(items, normalizedPageSize, nextCursor, hasMore));
    }

    public async Task<ServiceResult<AdminAduanResponse>> GetByIdRujukanForAdminAsync(
        Guid adminId,
        string idRujukan,
        CancellationToken cancellationToken = default)
    {
        if (!await _accountStatusCache.IsAdminActiveAsync(_dbContext, adminId, cancellationToken))
        {
            return ServiceResult<AdminAduanResponse>.Unauthorized(AdminUnauthorizedMessage);
        }

        if (!TryNormalizeIdRujukan(idRujukan, out string normalizedIdRujukan))
        {
            return ServiceResult<AdminAduanResponse>.NotFound("Aduan tidak dijumpai.");
        }

        CompiledQueries.AdminAduanRow? row = await CompiledQueries.GetAdminAduanByIdRujukanAsync(
            _dbContext,
            normalizedIdRujukan,
            cancellationToken);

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
                RowVersionToken.Encode(row.RowVersion),
                row.UpdatedByAdminId));
    }

    public async Task<ServiceResult<AduanImageResult>> OpenGambarForAdminAsync(
        Guid adminId,
        string idRujukan,
        CancellationToken cancellationToken = default)
    {
        if (!await _accountStatusCache.IsAdminActiveAsync(_dbContext, adminId, cancellationToken))
        {
            return ServiceResult<AduanImageResult>.Unauthorized(AdminUnauthorizedMessage);
        }

        if (!TryNormalizeIdRujukan(idRujukan, out string normalizedIdRujukan))
        {
            return ServiceResult<AduanImageResult>.NotFound("Gambar aduan tidak dijumpai.");
        }

        CompiledQueries.GambarMetadataRow? gambarMetadata = await CompiledQueries.GetAdminAduanGambarMetadataAsync(
            _dbContext,
            normalizedIdRujukan,
            cancellationToken);

        if (gambarMetadata is null)
        {
            return ServiceResult<AduanImageResult>.NotFound("Gambar aduan tidak dijumpai.");
        }

        return await OpenImageStreamAsync(
            normalizedIdRujukan,
            gambarMetadata.GambarPath,
            gambarMetadata.GambarContentType,
            cancellationToken);
    }

    public async Task<ServiceResult<AdminAduanResponse>> UpdateStatusAsync(
        Guid adminId,
        string idRujukan,
        UpdateAduanStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!await _accountStatusCache.IsAdminActiveAsync(_dbContext, adminId, cancellationToken))
        {
            return ServiceResult<AdminAduanResponse>.Unauthorized(AdminUnauthorizedMessage);
        }

        if (!TryParseRequiredStatus(request.Status, out StatusAduan newStatus))
        {
            return ServiceResult<AdminAduanResponse>.Validation(InvalidStatusMessage, errorField: "status");
        }

        string? noteError = ValidateText(
            request.CatatanAdmin,
            MaxCatatanAdminLength,
            "Catatan admin",
            isRequired: false,
            out string trimmedNote);

        if (noteError is not null)
        {
            return ServiceResult<AdminAduanResponse>.Validation(noteError, errorField: "catatanAdmin");
        }

        if (!RowVersionToken.TryDecode(request.RowVersion, out byte[] expectedRowVersion))
        {
            return ServiceResult<AdminAduanResponse>.Validation("Format RowVersion tidak sah.", errorField: "rowVersion");
        }

        if (!TryNormalizeIdRujukan(idRujukan, out string normalizedIdRujukan))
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

        string? transitionError = AduanStatusStateMachine.ValidateTransition(entity.Status, newStatus);
        if (transitionError is not null)
        {
            return ServiceResult<AdminAduanResponse>.Validation(transitionError, errorField: "status");
        }

        if (AduanStatusStateMachine.RequiresCatatanAdmin(newStatus) && string.IsNullOrEmpty(trimmedNote))
        {
            return ServiceResult<AdminAduanResponse>.Validation(
                "Catatan admin wajib diisi apabila menolak aduan.",
                errorField: "catatanAdmin");
        }

        // Bundarkan kepada milisaat agar sepadan dengan ketepatan SQL Server datetime2(3).
        DateTime targetUpdatedAtUtc = TruncateToMilliseconds(_timeProvider.GetUtcNow().UtcDateTime);
        string? targetCatatanAdmin = !string.IsNullOrEmpty(trimmedNote)
            ? trimmedNote
            : entity.CatatanAdmin;

        _dbContext.Entry(entity).Property(aduan => aduan.RowVersion).OriginalValue = expectedRowVersion;
        entity.Status = newStatus;
        entity.CatatanAdmin = targetCatatanAdmin;
        entity.UpdatedAtUtc = targetUpdatedAtUtc;
        entity.UpdatedByAdminId = adminId;

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Semak sama ada retry berlaku selepas SQL Server sempat commit kemas kini kita sendiri.
            AduanPelajar? current = await _dbContext.AduanPelajar
                .AsNoTracking()
                .Include(aduan => aduan.Pelajar)
                .FirstOrDefaultAsync(aduan => aduan.Id == entity.Id, CancellationToken.None);

            if (current is not null &&
                current.Status == newStatus &&
                current.UpdatedByAdminId == adminId &&
                current.UpdatedAtUtc == targetUpdatedAtUtc &&
                string.Equals(current.CatatanAdmin, targetCatatanAdmin, StringComparison.Ordinal))
            {
                _logger.LogInformation(
                    "Admin {AdminId} mengemas kini status aduan {IdRujukan} kepada {Status} (disahkan selepas retry).",
                    adminId,
                    current.IdRujukan,
                    newStatus);

                return ServiceResult<AdminAduanResponse>.Success(MapToAdminResponse(current));
            }

            return ServiceResult<AdminAduanResponse>.Conflict(
                "Aduan telah diubah oleh permintaan lain. Sila muat semula data dan cuba semula.");
        }

        _logger.LogInformation(
            "Admin {AdminId} mengemas kini status aduan {IdRujukan} kepada {Status}.",
            adminId,
            entity.IdRujukan,
            newStatus);

        return ServiceResult<AdminAduanResponse>.Success(MapToAdminResponse(entity));
    }

    private async Task<ServiceResult<AduanResponse>> CreateCoreAsync(
        Guid pelajarId,
        string? description,
        ImageUploadInput? gambar,
        CancellationToken cancellationToken)
    {
        string? validationError = ValidateText(
            description,
            MaxDescriptionLength,
            "Penerangan aduan (description)",
            isRequired: true,
            out string trimmedDescription);

        if (validationError is not null)
        {
            return ServiceResult<AduanResponse>.Validation(validationError, errorField: "description");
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
                return saveResult.ErrorType == ResultErrorType.ServiceUnavailable
                    ? ServiceResult<AduanResponse>.ServiceUnavailable(saveResult.ErrorMessage!)
                    : ServiceResult<AduanResponse>.Validation(saveResult.ErrorMessage!, errorField: "gambar");
            }

            storedGambarPath = saveResult.Value!.StorageKey;
            storedGambarContentType = saveResult.Value.ContentType;
        }

        DateTimeOffset nowOffsetUtc = _timeProvider.GetUtcNow();
        DateTime nowUtc = TruncateToMilliseconds(nowOffsetUtc.UtcDateTime);
        Guid entityId = Guid.CreateVersion7(nowOffsetUtc);
        AduanPelajar? persistedEntity = null;

        try
        {
            IExecutionStrategy executionStrategy = _dbContext.Database.CreateExecutionStrategy();

            for (int attempt = 1; attempt <= MaxIdRujukanAttempts; attempt++)
            {
                string candidateIdRujukan = GenerateIdRujukan(nowUtc.Year);
                AduanPelajar entity = new()
                {
                    Id = entityId,
                    IdRujukan = candidateIdRujukan,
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
                    persistedEntity = await executionStrategy.ExecuteAsync(async () =>
                    {
                        // Jika sambungan putus selepas SQL commit, jangan masukkan semula rekod atau padam gambar.
                        AduanPelajar? existing = await _dbContext.AduanPelajar
                            .AsNoTracking()
                            .FirstOrDefaultAsync(aduan => aduan.Id == entityId, cancellationToken);

                        if (existing is not null)
                        {
                            return existing;
                        }

                        _dbContext.ChangeTracker.Clear();
                        _dbContext.AduanPelajar.Add(entity);
                        await _dbContext.SaveChangesAsync(cancellationToken);
                        return entity;
                    });

                    break;
                }
                catch (DbUpdateException exception)
                    when (exception.InnerException is SqlException sqlException &&
                          sqlException.Number is 2601 or 2627)
                {
                    AduanPelajar? existing = await _dbContext.AduanPelajar
                        .AsNoTracking()
                        .FirstOrDefaultAsync(aduan => aduan.Id == entityId, CancellationToken.None);

                    if (existing is not null)
                    {
                        persistedEntity = existing;
                        break;
                    }

                    bool isIdRujukanCollision = sqlException.Message.Contains(
                        "UX_AduanPelajar_IdRujukan",
                        StringComparison.OrdinalIgnoreCase);

                    if (isIdRujukanCollision && attempt < MaxIdRujukanAttempts)
                    {
                        _logger.LogWarning(
                            "Pertembungan IdRujukan {IdRujukan} pada cubaan {Attempt}/{MaxAttempts}. Menjana kod baharu.",
                            candidateIdRujukan,
                            attempt,
                            MaxIdRujukanAttempts);
                        _dbContext.ChangeTracker.Clear();
                        continue;
                    }

                    throw;
                }
            }
        }
        catch (Exception exception)
        {
            if (storedGambarPath is not null)
            {
                // Hanya padam fail jika sah rekod belum wujud di SQL Server (elak fail yatim / 404 kekal).
                bool recordExists = false;
                try
                {
                    recordExists = await _dbContext.AduanPelajar
                        .AsNoTracking()
                        .AnyAsync(aduan => aduan.Id == entityId, CancellationToken.None);
                }
                catch (Exception checkException)
                {
                    _logger.LogWarning(
                        checkException,
                        "Tidak dapat mengesahkan status rekod aduan {AduanId} selepas ralat simpanan; fail gambar dikekalkan bagi elak 404 kekal.",
                        entityId);
                    recordExists = true;
                }

                if (!recordExists)
                {
                    await _fileStorageService.DeleteAsync(storedGambarPath, CancellationToken.None);
                }
            }

            _logger.LogError(exception, "Gagal menyimpan aduan baharu untuk pelajar {PelajarId}.", pelajarId);
            throw;
        }

        if (persistedEntity is null)
        {
            throw new InvalidOperationException("Gagal menjana IdRujukan aduan yang unik.");
        }

        return ServiceResult<AduanResponse>.Success(MapToStudentResponse(persistedEntity));
    }

    private async Task<ServiceResult<AduanImageResult>> OpenImageStreamAsync(
        string idRujukan,
        string gambarPath,
        string gambarContentType,
        CancellationToken cancellationToken)
    {
        ServiceResult<Stream> openResult = await _fileStorageService.OpenReadAsync(gambarPath, cancellationToken);
        if (!openResult.IsSuccess)
        {
            if (openResult.ErrorType == ResultErrorType.ServiceUnavailable)
            {
                return ServiceResult<AduanImageResult>.ServiceUnavailable(openResult.ErrorMessage!);
            }

            _logger.LogWarning(
                "Fail gambar bagi aduan {IdRujukan} tidak dijumpai di storan.",
                idRujukan);
            return ServiceResult<AduanImageResult>.NotFound("Gambar aduan tidak dijumpai.");
        }

        return ServiceResult<AduanImageResult>.Success(new AduanImageResult(openResult.Value!, gambarContentType));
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

        if (trimmedValue.Length == 0)
        {
            return isRequired ? $"{fieldLabel} wajib diisi." : null;
        }

        if (trimmedValue.Length > maxLength)
        {
            return $"{fieldLabel} tidak boleh melebihi {maxLength} aksara.";
        }

        if (TextSanitizer.HasDisallowedCharacters(trimmedValue, allowMultiline: true))
        {
            return $"{fieldLabel} mengandungi aksara kawalan atau halimunan berbahaya yang tidak dibenarkan.";
        }

        if (!TextSanitizer.HasVisibleContent(trimmedValue))
        {
            trimmedValue = string.Empty;
            return isRequired ? $"{fieldLabel} wajib diisi." : null;
        }

        return null;
    }

    private static string GenerateIdRujukan(int year)
    {
        string randomPart = RandomNumberGenerator.GetString(ReferenceCodeAlphabet, ReferenceCodeRandomLength);
        return $"ADN-{year}-{randomPart}";
    }

    private static bool TryNormalizeIdRujukan(string? rawIdRujukan, out string normalizedIdRujukan)
    {
        if (string.IsNullOrWhiteSpace(rawIdRujukan))
        {
            normalizedIdRujukan = string.Empty;
            return false;
        }

        string trimmed = rawIdRujukan.Trim();
        if (trimmed.Length == 0 || trimmed.Length > MaxIdRujukanLength || trimmed.Contains('\0'))
        {
            normalizedIdRujukan = string.Empty;
            return false;
        }

        normalizedIdRujukan = trimmed.ToUpperInvariant();
        return true;
    }

    private static async Task<string> ComputeCreateFingerprintAsync(
        string? description,
        ImageUploadInput? gambar,
        CancellationToken cancellationToken)
    {
        using IncrementalHash hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

        string normalizedDescription = description?.Trim() ?? string.Empty;
        hasher.AppendData(Encoding.UTF8.GetBytes(normalizedDescription));

        byte[] lengthBytes = new byte[sizeof(long)];
        BinaryPrimitives.WriteInt64BigEndian(lengthBytes, gambar?.Length ?? -1L);
        hasher.AppendData(lengthBytes);

        if (gambar is not null && gambar.Content.CanSeek)
        {
            long originalPosition = gambar.Content.Position;
            int sampleLength = (int)Math.Min(4096L, Math.Max(0L, gambar.Length));

            if (sampleLength > 0)
            {
                byte[] sample = ArrayPool<byte>.Shared.Rent(sampleLength);
                try
                {
                    int read = await gambar.Content.ReadAtLeastAsync(
                        sample.AsMemory(0, sampleLength),
                        sampleLength,
                        throwOnEndOfStream: false,
                        cancellationToken);

                    if (read > 0)
                    {
                        hasher.AppendData(sample.AsSpan(0, read));
                    }
                }
                finally
                {
                    ArrayPool<byte>.Shared.Return(sample);
                    gambar.Content.Position = originalPosition;
                }
            }
        }

        return Convert.ToHexString(hasher.GetHashAndReset());
    }

    private static DateTime TruncateToMilliseconds(DateTime utcDateTime)
    {
        long ticks = utcDateTime.Ticks - (utcDateTime.Ticks % TimeSpan.TicksPerMillisecond);
        return new DateTime(ticks, DateTimeKind.Utc);
    }

    private static AdminAduanResponse MapToAdminResponse(AduanPelajar entity)
    {
        bool adaGambar = entity.GambarPath is not null;
        string? gambarUrl = adaGambar ? $"/api/admin/aduan/{entity.IdRujukan}/gambar" : null;

        return new AdminAduanResponse(
            entity.Id,
            entity.IdRujukan,
            entity.PelajarId,
            entity.Pelajar.NoMatrik,
            entity.Pelajar.Nama,
            entity.Description,
            entity.Status.ToString(),
            entity.CatatanAdmin,
            adaGambar,
            gambarUrl,
            entity.CreatedAtUtc,
            entity.UpdatedAtUtc,
            RowVersionToken.Encode(entity.RowVersion),
            entity.UpdatedByAdminId);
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
