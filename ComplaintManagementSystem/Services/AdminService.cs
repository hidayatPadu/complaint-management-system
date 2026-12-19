using System.Globalization;
using ComplaintManagementSystem.Configuration;
using ComplaintManagementSystem.Data;
using ComplaintManagementSystem.Data.Entities;
using ComplaintManagementSystem.Interfaces;
using ComplaintManagementSystem.Models.Admin;
using ComplaintManagementSystem.Models.Auth;
using ComplaintManagementSystem.Models.Common;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ComplaintManagementSystem.Services;

public sealed class AdminService : IAdminService
{
    private const string GenericLoginErrorMessage = "Maklumat log masuk tidak sah.";
    private const string AdminUnauthorizedMessage = "Akaun admin tidak sah atau tidak aktif.";
    private const string DuplicatePelajarMessage = "NoMatrik atau Email sudah didaftarkan.";
    private const int MaxPageSize = 50;
    private static readonly DateOnly MinDateOfBirth = new(1900, 1, 1);

    // Hash palsu dijana sekali semasa permulaan untuk menghalang timing attack.
    private static readonly Admin DummyAdmin = new();
    private static readonly string DummyPasswordHash =
        new PasswordHasher<Admin>().HashPassword(DummyAdmin, "admin-timing-attack-guard-placeholder");

    private readonly AppDbContext _dbContext;
    private readonly IPasswordHasher<Admin> _adminPasswordHasher;
    private readonly IPasswordHasher<Pelajar> _pelajarPasswordHasher;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<AdminService> _logger;

    public AdminService(
        AppDbContext dbContext,
        IPasswordHasher<Admin> adminPasswordHasher,
        IPasswordHasher<Pelajar> pelajarPasswordHasher,
        IJwtTokenService jwtTokenService,
        TimeProvider timeProvider,
        ILogger<AdminService> logger)
    {
        _dbContext = dbContext;
        _adminPasswordHasher = adminPasswordHasher;
        _pelajarPasswordHasher = pelajarPasswordHasher;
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

    public async Task<ServiceResult<AdminPelajarResponse>> CreatePelajarAsync(
        Guid adminId,
        CreatePelajarRequest request,
        CancellationToken cancellationToken = default)
    {
        bool adminAktif = await IsAdminActiveAsync(adminId, cancellationToken);
        if (!adminAktif)
        {
            return ServiceResult<AdminPelajarResponse>.Unauthorized(AdminUnauthorizedMessage);
        }

        DateTimeOffset nowOffsetUtc = _timeProvider.GetUtcNow();
        DateTime nowUtc = nowOffsetUtc.UtcDateTime;

        string? validationError = ValidateAndNormalizeCreateRequest(
            request,
            DateOnly.FromDateTime(nowUtc),
            out string normalizedNoMatrik,
            out string normalizedEmail,
            out string trimmedNama,
            out DateOnly dateOfBirth,
            out string password);

        if (validationError is not null)
        {
            return ServiceResult<AdminPelajarResponse>.Validation(validationError);
        }

        bool alreadyExists = await _dbContext.Pelajar
            .AsNoTracking()
            .AnyAsync(
                p => p.NoMatrik == normalizedNoMatrik || p.Email == normalizedEmail,
                cancellationToken);

        if (alreadyExists)
        {
            return ServiceResult<AdminPelajarResponse>.Conflict(DuplicatePelajarMessage);
        }

        Pelajar pelajar = new()
        {
            Id = Guid.CreateVersion7(nowOffsetUtc),
            NoMatrik = normalizedNoMatrik,
            Email = normalizedEmail,
            Nama = trimmedNama,
            DateOfBirth = dateOfBirth,
            IsActive = true,
            CreatedAtUtc = nowUtc
        };

        pelajar.PasswordHash = _pelajarPasswordHasher.HashPassword(pelajar, password);

        try
        {
            _dbContext.Pelajar.Add(pelajar);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is SqlException sqlException &&
                  sqlException.Number is 2601 or 2627)
        {
            // Benteng terakhir jika dua pendaftaran serentak cuba guna NoMatrik/Email sama.
            return ServiceResult<AdminPelajarResponse>.Conflict(DuplicatePelajarMessage);
        }

        _logger.LogInformation(
            "Admin {AdminId} mendaftarkan pelajar baharu {PelajarId} ({NoMatrik}).",
            adminId,
            pelajar.Id,
            pelajar.NoMatrik);

        return ServiceResult<AdminPelajarResponse>.Success(MapToResponse(pelajar));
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

        List<AdminPelajarResponse> items = await query
            .OrderByDescending(p => p.CreatedAtUtc)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .Select(p => new AdminPelajarResponse(
                p.Id,
                p.NoMatrik,
                p.Email,
                p.Nama,
                p.DateOfBirth,
                p.IsActive,
                p.CreatedAtUtc,
                p.UpdatedAtUtc))
            .ToListAsync(cancellationToken);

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
        bool isActive,
        CancellationToken cancellationToken = default)
    {
        bool adminAktif = await IsAdminActiveAsync(adminId, cancellationToken);
        if (!adminAktif)
        {
            return ServiceResult<AdminPelajarResponse>.Unauthorized(AdminUnauthorizedMessage);
        }

        Pelajar? pelajar = await _dbContext.Pelajar
            .FirstOrDefaultAsync(p => p.Id == pelajarId, cancellationToken);

        if (pelajar is null)
        {
            return ServiceResult<AdminPelajarResponse>.NotFound("Pelajar tidak dijumpai.");
        }

        pelajar.IsActive = isActive;
        pelajar.UpdatedAtUtc = _timeProvider.GetUtcNow().UtcDateTime;

        await _dbContext.SaveChangesAsync(cancellationToken);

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

    private static string? ValidateAndNormalizeCreateRequest(
        CreatePelajarRequest request,
        DateOnly todayUtc,
        out string normalizedNoMatrik,
        out string normalizedEmail,
        out string trimmedNama,
        out DateOnly dateOfBirth,
        out string password)
    {
        normalizedNoMatrik = request.NoMatrik?.Trim().ToUpperInvariant() ?? string.Empty;
        normalizedEmail = request.Email?.Trim().ToLowerInvariant() ?? string.Empty;
        trimmedNama = request.Nama?.Trim() ?? string.Empty;
        dateOfBirth = request.DateOfBirth ?? DateOnly.MinValue;
        password = request.Password ?? string.Empty;

        if (normalizedNoMatrik.Length is < 3 or > 32 || !IsValidNoMatrik(normalizedNoMatrik))
        {
            return "NoMatrik mesti antara 3 hingga 32 aksara dan hanya mengandungi huruf, nombor, '-' atau '_'.";
        }

        if (string.IsNullOrWhiteSpace(normalizedEmail) ||
            normalizedEmail.Length > 256 ||
            !normalizedEmail.Contains('@') ||
            HasDisallowedCharacters(normalizedEmail))
        {
            return "Format email tidak sah.";
        }

        if (trimmedNama.Length is < 2 or > 150 || HasDisallowedCharacters(trimmedNama))
        {
            return "Nama mesti antara 2 hingga 150 aksara tanpa aksara kawalan atau halimunan.";
        }

        if (!request.DateOfBirth.HasValue || dateOfBirth < MinDateOfBirth || dateOfBirth > todayUtc)
        {
            return "Tarikh lahir tidak sah.";
        }

        if (!IsStrongPassword(password))
        {
            return "Kata laluan mesti sekurang-kurangnya 8 aksara dan mengandungi huruf besar, huruf kecil, nombor, dan simbol.";
        }

        return null;
    }

    private static bool IsValidNoMatrik(string noMatrik)
    {
        foreach (char character in noMatrik)
        {
            if (!char.IsAsciiLetterOrDigit(character) && character is not ('-' or '_'))
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasDisallowedCharacters(string value)
    {
        foreach (char character in value)
        {
            if (char.IsControl(character) ||
                char.GetUnicodeCategory(character) == UnicodeCategory.Format)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsStrongPassword(string password)
    {
        if (password.Length is < 8 or > 128 || password.Contains('\0'))
        {
            return false;
        }

        bool hasUpper = false;
        bool hasLower = false;
        bool hasDigit = false;
        bool hasSymbol = false;

        foreach (char character in password)
        {
            if (char.IsUpper(character))
            {
                hasUpper = true;
            }
            else if (char.IsLower(character))
            {
                hasLower = true;
            }
            else if (char.IsDigit(character))
            {
                hasDigit = true;
            }
            else if (!char.IsWhiteSpace(character))
            {
                hasSymbol = true;
            }
        }

        return hasUpper && hasLower && hasDigit && hasSymbol;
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
            pelajar.UpdatedAtUtc);
    }
}
