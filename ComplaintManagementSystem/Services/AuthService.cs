using ComplaintManagementSystem.Configuration;
using ComplaintManagementSystem.Data;
using ComplaintManagementSystem.Data.Entities;
using ComplaintManagementSystem.Interfaces;
using ComplaintManagementSystem.Models.Auth;
using ComplaintManagementSystem.Models.Common;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ComplaintManagementSystem.Services;

public sealed class AuthService : IAuthService
{
    private const string GenericLoginErrorMessage = "Maklumat log masuk tidak sah.";

    // Hash palsu dijana sekali semasa permulaan untuk menghalang timing attack (user enumeration).
    private static readonly Pelajar DummyPelajar = new();
    private static readonly string DummyPasswordHash =
        new PasswordHasher<Pelajar>().HashPassword(DummyPelajar, "timing-attack-guard-placeholder");

    private readonly AppDbContext _dbContext;
    private readonly IPasswordHasher<Pelajar> _passwordHasher;
    private readonly IJwtTokenService _jwtTokenService;

    public AuthService(
        AppDbContext dbContext,
        IPasswordHasher<Pelajar> passwordHasher,
        IJwtTokenService jwtTokenService)
    {
        _dbContext = dbContext;
        _passwordHasher = passwordHasher;
        _jwtTokenService = jwtTokenService;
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

    public async Task<PelajarProfileResponse?> GetProfileAsync(
        Guid pelajarId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Pelajar
            .AsNoTracking()
            .Where(p => p.Id == pelajarId && p.IsActive)
            .Select(p => new PelajarProfileResponse(
                p.Id,
                p.NoMatrik,
                p.Email,
                p.Nama))
            .FirstOrDefaultAsync(cancellationToken);
    }
}
