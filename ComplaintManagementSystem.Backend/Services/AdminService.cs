using ComplaintManagementSystem.Backend.Configuration;
using ComplaintManagementSystem.Backend.Data;
using ComplaintManagementSystem.Backend.Data.Entities;
using ComplaintManagementSystem.Backend.Data.Queries;
using ComplaintManagementSystem.Backend.Interfaces;
using ComplaintManagementSystem.Backend.Models.Admin;
using ComplaintManagementSystem.Backend.Models.Auth;
using ComplaintManagementSystem.Backend.Models.Common;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ComplaintManagementSystem.Backend.Services;

public sealed class AdminService : IAdminService
{
    private const string GenericLoginErrorMessage = "Maklumat log masuk tidak sah.";
    private const string AdminUnauthorizedMessage = "Akaun admin tidak sah atau tidak aktif.";
    private const int MaxPageSize = 50;

    // Hash palsu dijana sekali semasa permulaan untuk menghalang timing attack.
    private static readonly Admin DummyAdmin = new();
    private static readonly string DummyPasswordHash =
        new PasswordHasher<Admin>().HashPassword(DummyAdmin, "admin-timing-attack-guard-placeholder");

    private readonly AppDbContext _dbContext;
    private readonly IPasswordHasher<Admin> _adminPasswordHasher;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly IAccountStatusCache _accountStatusCache;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<AdminService> _logger;

    public AdminService(
        AppDbContext dbContext,
        IPasswordHasher<Admin> adminPasswordHasher,
        IJwtTokenService jwtTokenService,
        IAccountStatusCache accountStatusCache,
        TimeProvider timeProvider,
        ILogger<AdminService> logger)
    {
        _dbContext = dbContext;
        _adminPasswordHasher = adminPasswordHasher;
        _jwtTokenService = jwtTokenService;
        _accountStatusCache = accountStatusCache;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<ServiceResult<AuthTokenResponse<AdminProfileResponse>>> LoginAsync(
        AdminLoginRequest request,
        CancellationToken cancellationToken = default)
    {
        string email = request.Email?.Trim().ToLowerInvariant() ?? string.Empty;
        string password = request.Password ?? string.Empty;

        if (string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrEmpty(password) ||
            email.Contains('\0') ||
            password.Contains('\0'))
        {
            return ServiceResult<AuthTokenResponse<AdminProfileResponse>>.Unauthorized(GenericLoginErrorMessage);
        }

        Admin? admin = await CompiledQueries.GetAdminByEmailAsync(_dbContext, email, cancellationToken);

        if (admin is null || !admin.IsActive)
        {
            _adminPasswordHasher.VerifyHashedPassword(DummyAdmin, DummyPasswordHash, password);
            return ServiceResult<AuthTokenResponse<AdminProfileResponse>>.Unauthorized(GenericLoginErrorMessage);
        }

        PasswordVerificationResult verificationResult = _adminPasswordHasher.VerifyHashedPassword(
            admin,
            admin.PasswordHash,
            password);

        if (verificationResult == PasswordVerificationResult.Failed)
        {
            return ServiceResult<AuthTokenResponse<AdminProfileResponse>>.Unauthorized(GenericLoginErrorMessage);
        }

        if (verificationResult == PasswordVerificationResult.SuccessRehashNeeded)
        {
            string upgradedHash = _adminPasswordHasher.HashPassword(admin, password);
            DateTime nowUtc = TruncateToMilliseconds(_timeProvider.GetUtcNow().UtcDateTime);

            await _dbContext.Admin
                .Where(a => a.Id == admin.Id)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(a => a.PasswordHash, upgradedHash)
                        .SetProperty(a => a.UpdatedAtUtc, nowUtc),
                    cancellationToken);

            _logger.LogInformation("Hash kata laluan admin {AdminId} dinaik taraf.", admin.Id);
        }

        GeneratedToken generatedToken = _jwtTokenService.GenerateToken(
            admin.Id,
            admin.Nama,
            AppPolicies.RoleAdmin);

        AdminProfileResponse profile = new(admin.Id, admin.Email, admin.Nama);
        return ServiceResult<AuthTokenResponse<AdminProfileResponse>>.Success(
            new AuthTokenResponse<AdminProfileResponse>(
                generatedToken.Token,
                generatedToken.ExpiresAtUtc,
                profile));
    }

    public async Task<ServiceResult<PagedResponse<AdminPelajarResponse>>> GetPelajarListAsync(
        Guid adminId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        bool adminAktif = await _accountStatusCache.IsAdminActiveAsync(_dbContext, adminId, cancellationToken);
        if (!adminAktif)
        {
            return ServiceResult<PagedResponse<AdminPelajarResponse>>.Unauthorized(AdminUnauthorizedMessage);
        }

        int normalizedPage = Math.Max(1, page);
        int normalizedPageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        IQueryable<Pelajar> query = _dbContext.Pelajar.AsNoTracking();
        int totalCount = await query.CountAsync(cancellationToken);

        // Kira offset menggunakan long bagi menghalang integer overflow (SQL 500 OFFSET negatif).
        long offset = (long)(normalizedPage - 1) * normalizedPageSize;
        if (totalCount == 0 || offset >= totalCount)
        {
            return ServiceResult<PagedResponse<AdminPelajarResponse>>.Success(
                new PagedResponse<AdminPelajarResponse>([], normalizedPage, normalizedPageSize, totalCount));
        }

        var rows = await query
            .OrderByDescending(p => p.CreatedAtUtc)
            .ThenByDescending(p => p.Id)
            .Skip((int)offset)
            .Take(normalizedPageSize)
            .Select(p => new
            {
                p.Id,
                p.NoMatrik,
                p.Email,
                p.Nama,
                p.DateOfBirth,
                p.IsActive,
                p.CreatedAtUtc,
                p.UpdatedAtUtc,
                p.RowVersion
            })
            .ToListAsync(cancellationToken);

        List<AdminPelajarResponse> items = rows
            .Select(row => new AdminPelajarResponse(
                row.Id,
                row.NoMatrik,
                row.Email,
                row.Nama,
                row.DateOfBirth,
                row.IsActive,
                row.CreatedAtUtc,
                row.UpdatedAtUtc,
                RowVersionToken.Encode(row.RowVersion)))
            .ToList();

        return ServiceResult<PagedResponse<AdminPelajarResponse>>.Success(
            new PagedResponse<AdminPelajarResponse>(
                items,
                normalizedPage,
                normalizedPageSize,
                totalCount));
    }

    public async Task<ServiceResult<CursorPagedResponse<AdminPelajarResponse>>> GetPelajarCursorListAsync(
        Guid adminId,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        bool adminAktif = await _accountStatusCache.IsAdminActiveAsync(_dbContext, adminId, cancellationToken);
        if (!adminAktif)
        {
            return ServiceResult<CursorPagedResponse<AdminPelajarResponse>>.Unauthorized(AdminUnauthorizedMessage);
        }

        DateTime cursorCreatedAtUtc = default;
        Guid cursorId = Guid.Empty;
        bool hasCursor = !string.IsNullOrWhiteSpace(cursor);

        if (hasCursor && !KeysetCursor.TryDecode(cursor, out cursorCreatedAtUtc, out cursorId))
        {
            return ServiceResult<CursorPagedResponse<AdminPelajarResponse>>.Validation(
                "Format cursor tidak sah.",
                errorField: "cursor");
        }

        int normalizedPageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        IQueryable<Pelajar> query = _dbContext.Pelajar.AsNoTracking();
        if (hasCursor)
        {
            query = query.Where(p =>
                p.CreatedAtUtc <= cursorCreatedAtUtc &&
                (p.CreatedAtUtc < cursorCreatedAtUtc || p.Id.CompareTo(cursorId) < 0));
        }

        var rows = await query
            .OrderByDescending(p => p.CreatedAtUtc)
            .ThenByDescending(p => p.Id)
            .Take(normalizedPageSize + 1)
            .Select(p => new
            {
                p.Id,
                p.NoMatrik,
                p.Email,
                p.Nama,
                p.DateOfBirth,
                p.IsActive,
                p.CreatedAtUtc,
                p.UpdatedAtUtc,
                p.RowVersion
            })
            .ToListAsync(cancellationToken);

        bool hasMore = rows.Count > normalizedPageSize;
        int takeCount = hasMore ? normalizedPageSize : rows.Count;

        List<AdminPelajarResponse> items = new(takeCount);
        for (int index = 0; index < takeCount; index++)
        {
            var row = rows[index];
            items.Add(new AdminPelajarResponse(
                row.Id,
                row.NoMatrik,
                row.Email,
                row.Nama,
                row.DateOfBirth,
                row.IsActive,
                row.CreatedAtUtc,
                row.UpdatedAtUtc,
                RowVersionToken.Encode(row.RowVersion)));
        }

        string? nextCursor = hasMore && items.Count > 0
            ? KeysetCursor.Encode(items[^1].CreatedAtUtc, items[^1].Id)
            : null;

        return ServiceResult<CursorPagedResponse<AdminPelajarResponse>>.Success(
            new CursorPagedResponse<AdminPelajarResponse>(items, normalizedPageSize, nextCursor, hasMore));
    }

    public async Task<ServiceResult<AdminPelajarResponse>> UpdatePelajarStatusAsync(
        Guid adminId,
        Guid pelajarId,
        UpdatePelajarStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        bool adminAktif = await _accountStatusCache.IsAdminActiveAsync(_dbContext, adminId, cancellationToken);
        if (!adminAktif)
        {
            return ServiceResult<AdminPelajarResponse>.Unauthorized(AdminUnauthorizedMessage);
        }

        if (!request.IsActive.HasValue)
        {
            return ServiceResult<AdminPelajarResponse>.Validation(
                "Status IsActive wajib diisi.",
                errorField: "isActive");
        }

        if (!RowVersionToken.TryDecode(request.RowVersion, out byte[] expectedRowVersion))
        {
            return ServiceResult<AdminPelajarResponse>.Validation(
                "Format RowVersion tidak sah.",
                errorField: "rowVersion");
        }

        Pelajar? pelajar = await _dbContext.Pelajar
            .FirstOrDefaultAsync(p => p.Id == pelajarId, cancellationToken);

        if (pelajar is null)
        {
            return ServiceResult<AdminPelajarResponse>.NotFound("Pelajar tidak dijumpai.");
        }

        if (!pelajar.RowVersion.AsSpan().SequenceEqual(expectedRowVersion))
        {
            _accountStatusCache.InvalidatePelajar(pelajar.Id);
            return ServiceResult<AdminPelajarResponse>.Conflict(
                "Rekod pelajar telah diubah oleh permintaan lain. Sila muat semula data dan cuba semula.");
        }

        bool isActive = request.IsActive.Value;

        // Elak penulisan DB tidak perlu (no-op) jika nilai status sudah sama.
        if (pelajar.IsActive == isActive)
        {
            return ServiceResult<AdminPelajarResponse>.Success(MapToResponse(pelajar));
        }

        // Bundarkan kepada milisaat agar sepadan dengan ketepatan SQL Server datetime2(3).
        DateTime targetUpdatedAtUtc = TruncateToMilliseconds(_timeProvider.GetUtcNow().UtcDateTime);

        _dbContext.Entry(pelajar).Property(p => p.RowVersion).OriginalValue = expectedRowVersion;
        pelajar.IsActive = isActive;
        pelajar.UpdatedAtUtc = targetUpdatedAtUtc;

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Batalkan cache secara defensif pada sebarang konflik supaya status basi tidak kekal selama 20 saat.
            _accountStatusCache.InvalidatePelajar(pelajar.Id);

            // Semak sama ada retry berlaku selepas SQL Server sempat commit mutasi kita sendiri.
            Pelajar? current = await _dbContext.Pelajar
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == pelajar.Id, CancellationToken.None);

            if (current is not null &&
                current.IsActive == isActive &&
                current.UpdatedAtUtc == targetUpdatedAtUtc)
            {
                _logger.LogInformation(
                    "Admin {AdminId} mengemas kini status IsActive={IsActive} bagi pelajar {PelajarId} (disahkan selepas retry).",
                    adminId,
                    isActive,
                    current.Id);

                return ServiceResult<AdminPelajarResponse>.Success(MapToResponse(current));
            }

            return ServiceResult<AdminPelajarResponse>.Conflict(
                "Rekod pelajar telah diubah oleh permintaan lain. Sila muat semula data dan cuba semula.");
        }

        // Batalkan cache status aktif sejurus SaveChangesAsync berjaya.
        _accountStatusCache.InvalidatePelajar(pelajar.Id);

        _logger.LogInformation(
            "Admin {AdminId} mengemas kini status IsActive={IsActive} bagi pelajar {PelajarId}.",
            adminId,
            isActive,
            pelajar.Id);

        return ServiceResult<AdminPelajarResponse>.Success(MapToResponse(pelajar));
    }

    private static DateTime TruncateToMilliseconds(DateTime utcDateTime)
    {
        long ticks = utcDateTime.Ticks - (utcDateTime.Ticks % TimeSpan.TicksPerMillisecond);
        return new DateTime(ticks, DateTimeKind.Utc);
    }

    private static AdminPelajarResponse MapToResponse(Pelajar pelajar)
    {
        return new AdminPelajarResponse(
            pelajar.Id,
            pelajar.NoMatrik,
            pelajar.Email,
            pelajar.Nama,
            pelajar.DateOfBirth,
            pelajar.IsActive,
            pelajar.CreatedAtUtc,
            pelajar.UpdatedAtUtc,
            RowVersionToken.Encode(pelajar.RowVersion));
    }
}
