using ComplaintManagementSystem.Configuration;
using ComplaintManagementSystem.Data;
using ComplaintManagementSystem.Data.Entities;
using ComplaintManagementSystem.Interfaces;
using ComplaintManagementSystem.Models.Admin;
using ComplaintManagementSystem.Models.Auth;
using ComplaintManagementSystem.Models.Common;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ComplaintManagementSystem.Services;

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
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<AdminService> _logger;

    public AdminService(
        AppDbContext dbContext,
        IPasswordHasher<Admin> adminPasswordHasher,
        IJwtTokenService jwtTokenService,
        TimeProvider timeProvider,
        ILogger<AdminService> logger)
    {
        _dbContext = dbContext;
        _adminPasswordHasher = adminPasswordHasher;
        _jwtTokenService = jwtTokenService;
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

        // Carian indeks unik tepat UX_Admin_Email.
        Admin? admin = await _dbContext.Admin
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Email == email, cancellationToken);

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
        bool adminAktif = await IsAdminActiveAsync(adminId, cancellationToken);
        if (!adminAktif)
        {
            return ServiceResult<PagedResponse<AdminPelajarResponse>>.Unauthorized(AdminUnauthorizedMessage);
        }

        int normalizedPage = Math.Max(1, page);
        int normalizedPageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        IQueryable<Pelajar> query = _dbContext.Pelajar.AsNoTracking();
        int totalCount = await query.CountAsync(cancellationToken);

        var rows = await query
            .OrderByDescending(p => p.CreatedAtUtc)
            .Skip((normalizedPage - 1) * normalizedPageSize)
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

    public async Task<ServiceResult<AdminPelajarResponse>> UpdatePelajarStatusAsync(
        Guid adminId,
        Guid pelajarId,
        UpdatePelajarStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        bool adminAktif = await IsAdminActiveAsync(adminId, cancellationToken);
        if (!adminAktif)
        {
            return ServiceResult<AdminPelajarResponse>.Unauthorized(AdminUnauthorizedMessage);
        }

        if (!request.IsActive.HasValue)
        {
            return ServiceResult<AdminPelajarResponse>.Validation("Status IsActive wajib diisi.");
        }

        if (!RowVersionToken.TryDecode(request.RowVersion, out byte[] expectedRowVersion))
        {
            return ServiceResult<AdminPelajarResponse>.Validation("Format RowVersion tidak sah.");
        }

        Pelajar? pelajar = await _dbContext.Pelajar
            .FirstOrDefaultAsync(p => p.Id == pelajarId, cancellationToken);

        if (pelajar is null)
        {
            return ServiceResult<AdminPelajarResponse>.NotFound("Pelajar tidak dijumpai.");
        }

        if (!pelajar.RowVersion.AsSpan().SequenceEqual(expectedRowVersion))
        {
            return ServiceResult<AdminPelajarResponse>.Conflict(
                "Rekod pelajar telah diubah oleh permintaan lain. Sila muat semula data dan cuba semula.");
        }

        bool isActive = request.IsActive.Value;
        _dbContext.Entry(pelajar).Property(p => p.RowVersion).OriginalValue = expectedRowVersion;
        pelajar.IsActive = isActive;
        pelajar.UpdatedAtUtc = _timeProvider.GetUtcNow().UtcDateTime;

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceResult<AdminPelajarResponse>.Conflict(
                "Rekod pelajar telah diubah oleh permintaan lain. Sila muat semula data dan cuba semula.");
        }

        _logger.LogInformation(
            "Admin {AdminId} mengemas kini status IsActive={IsActive} bagi pelajar {PelajarId}.",
            adminId,
            isActive,
            pelajar.Id);

        return ServiceResult<AdminPelajarResponse>.Success(MapToResponse(pelajar));
    }

    private Task<bool> IsAdminActiveAsync(Guid adminId, CancellationToken cancellationToken)
    {
        return _dbContext.Admin
            .AsNoTracking()
            .AnyAsync(a => a.Id == adminId && a.IsActive, cancellationToken);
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
