using System.Globalization;
using ComplaintManagementSystem.Configuration;
using ComplaintManagementSystem.Data;
using ComplaintManagementSystem.Data.Entities;
using ComplaintManagementSystem.Interfaces;
using ComplaintManagementSystem.Models.Auth;
using ComplaintManagementSystem.Models.Common;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ComplaintManagementSystem.Services;

public sealed class AuthService : IAuthService
{
    private const string GenericLoginErrorMessage = "Maklumat log masuk tidak sah.";
    private const string DuplicatePelajarMessage = "NoMatrik atau Email sudah didaftarkan.";
    private static readonly DateOnly MinDateOfBirth = new(1900, 1, 1);

    // Hash palsu dijana sekali semasa permulaan untuk menghalang timing attack (user enumeration).
    private static readonly Pelajar DummyPelajar = new();
    private static readonly string DummyPasswordHash =
        new PasswordHasher<Pelajar>().HashPassword(DummyPelajar, "timing-attack-guard-placeholder");

    private readonly AppDbContext _dbContext;
    private readonly IPasswordHasher<Pelajar> _passwordHasher;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        AppDbContext dbContext,
        IPasswordHasher<Pelajar> passwordHasher,
        IJwtTokenService jwtTokenService,
        TimeProvider timeProvider,
        ILogger<AuthService> logger)
    {
        _dbContext = dbContext;
        _passwordHasher = passwordHasher;
        _jwtTokenService = jwtTokenService;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<ServiceResult<AuthTokenResponse<PelajarProfileResponse>>> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset nowOffsetUtc = _timeProvider.GetUtcNow();
        DateTime nowUtc = nowOffsetUtc.UtcDateTime;

        string? validationError = ValidateAndNormalizeRegisterRequest(
            request,
            DateOnly.FromDateTime(nowUtc),
            out string normalizedNoMatrik,
            out string normalizedEmail,
            out string trimmedNama,
            out DateOnly dateOfBirth,
            out string password);

        if (validationError is not null)
        {
            return ServiceResult<AuthTokenResponse<PelajarProfileResponse>>.Validation(validationError);
        }

        // Dua carian indeks unik berasingan (elak SQL OR scan).
        bool noMatrikExists = await _dbContext.Pelajar
            .AsNoTracking()
            .AnyAsync(p => p.NoMatrik == normalizedNoMatrik, cancellationToken);

        if (noMatrikExists)
        {
            return ServiceResult<AuthTokenResponse<PelajarProfileResponse>>.Conflict(DuplicatePelajarMessage);
        }

        bool emailExists = await _dbContext.Pelajar
            .AsNoTracking()
            .AnyAsync(p => p.Email == normalizedEmail, cancellationToken);

        if (emailExists)
        {
            return ServiceResult<AuthTokenResponse<PelajarProfileResponse>>.Conflict(DuplicatePelajarMessage);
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

        pelajar.PasswordHash = _passwordHasher.HashPassword(pelajar, password);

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
            return ServiceResult<AuthTokenResponse<PelajarProfileResponse>>.Conflict(DuplicatePelajarMessage);
        }

        _logger.LogInformation(
            "Pelajar baharu mendaftar {PelajarId} ({NoMatrik}).",
            pelajar.Id,
            pelajar.NoMatrik);

        GeneratedToken generatedToken = _jwtTokenService.GenerateToken(
            pelajar.Id,
            pelajar.Nama,
            AppPolicies.RolePelajar);

        PelajarProfileResponse profile = new(
            pelajar.Id,
            pelajar.NoMatrik,
            pelajar.Email,
            pelajar.Nama);

        return ServiceResult<AuthTokenResponse<PelajarProfileResponse>>.Success(
            new AuthTokenResponse<PelajarProfileResponse>(
                generatedToken.Token,
                generatedToken.ExpiresAtUtc,
                profile));
    }

    public async Task<ServiceResult<AuthTokenResponse<PelajarProfileResponse>>> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        string identifier = request.Identifier?.Trim() ?? string.Empty;
        string password = request.Password ?? string.Empty;

        if (string.IsNullOrWhiteSpace(identifier) ||
            string.IsNullOrEmpty(password) ||
            identifier.Contains('\0') ||
            password.Contains('\0'))
        {
            return ServiceResult<AuthTokenResponse<PelajarProfileResponse>>.Unauthorized(GenericLoginErrorMessage);
        }

        // Guna satu carian indeks unik tepat (Email atau NoMatrik) untuk prestasi maksimum.
        Pelajar? pelajar;
        if (identifier.Contains('@'))
        {
            string normalizedEmail = identifier.ToLowerInvariant();
            pelajar = await _dbContext.Pelajar
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Email == normalizedEmail, cancellationToken);
        }
        else
        {
            string normalizedNoMatrik = identifier.ToUpperInvariant();
            pelajar = await _dbContext.Pelajar
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.NoMatrik == normalizedNoMatrik, cancellationToken);
        }

        if (pelajar is null || !pelajar.IsActive)
        {
            _passwordHasher.VerifyHashedPassword(DummyPelajar, DummyPasswordHash, password);
            return ServiceResult<AuthTokenResponse<PelajarProfileResponse>>.Unauthorized(GenericLoginErrorMessage);
        }

        PasswordVerificationResult verificationResult = _passwordHasher.VerifyHashedPassword(
            pelajar,
            pelajar.PasswordHash,
            password);

        if (verificationResult == PasswordVerificationResult.Failed)
        {
            return ServiceResult<AuthTokenResponse<PelajarProfileResponse>>.Unauthorized(GenericLoginErrorMessage);
        }

        GeneratedToken generatedToken = _jwtTokenService.GenerateToken(
            pelajar.Id,
            pelajar.Nama,
            AppPolicies.RolePelajar);

        PelajarProfileResponse profile = new(
            pelajar.Id,
            pelajar.NoMatrik,
            pelajar.Email,
            pelajar.Nama);

        return ServiceResult<AuthTokenResponse<PelajarProfileResponse>>.Success(
            new AuthTokenResponse<PelajarProfileResponse>(
                generatedToken.Token,
                generatedToken.ExpiresAtUtc,
                profile));
    }

    private static string? ValidateAndNormalizeRegisterRequest(
        RegisterRequest request,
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

        if (!IsValidEmailFormat(normalizedEmail))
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

    private static bool IsValidEmailFormat(string email)
    {
        if (string.IsNullOrWhiteSpace(email) ||
            email.Length > 256 ||
            HasDisallowedCharacters(email))
        {
            return false;
        }

        foreach (char character in email)
        {
            if (char.IsWhiteSpace(character))
            {
                return false;
            }
        }

        int atIndex = email.IndexOf('@');
        if (atIndex <= 0 || atIndex >= email.Length - 1 || email.LastIndexOf('@') != atIndex)
        {
            return false;
        }

        ReadOnlySpan<char> domain = email.AsSpan(atIndex + 1);
        int dotIndex = domain.IndexOf('.');
        int lastDotIndex = domain.LastIndexOf('.');

        return dotIndex > 0 &&
               lastDotIndex < domain.Length - 1 &&
               !domain.Contains("..", StringComparison.Ordinal);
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
}
