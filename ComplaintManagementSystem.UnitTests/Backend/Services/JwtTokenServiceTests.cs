using System.Text;
using ComplaintManagementSystem.Backend.Configuration;
using ComplaintManagementSystem.Backend.Models.Common;
using ComplaintManagementSystem.Backend.Services;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace ComplaintManagementSystem.UnitTests.Backend.Services;

public sealed class JwtTokenServiceTests
{
    private const string Secret = "unit-test-only-hmac-sha256-secret-key-at-least-64-characters-long!";
    private const string Issuer = "ComplaintManagementSystem";
    private const string Audience = "ComplaintManagementSystemUsers";

    [Fact]
    public async Task GenerateToken_ProducesCryptographicallyValidHs256JwtWithExpectedClaims()
    {
        DateTimeOffset fixedNow = DateTimeOffset.UtcNow;
        JwtTokenService service = CreateService(fixedNow, expireMinutes: 45);
        Guid userId = Guid.CreateVersion7(fixedNow);

        GeneratedToken result = service.GenerateToken(userId, "Ali Bin Abu", AppPolicies.RolePelajar);

        Assert.False(string.IsNullOrWhiteSpace(result.Token));
        Assert.Equal(fixedNow.UtcDateTime.AddMinutes(45), result.ExpiresAtUtc);

        JsonWebTokenHandler handler = new();
        TokenValidationResult validation = await handler.ValidateTokenAsync(result.Token, CreateValidationParameters(Secret, Issuer, Audience));

        Assert.True(validation.IsValid);
        JsonWebToken jwt = handler.ReadJsonWebToken(result.Token);
        Assert.Equal("HS256", jwt.Alg);
        Assert.Equal(userId.ToString(), jwt.Subject);
        Assert.Equal("Ali Bin Abu", jwt.GetClaim(JwtRegisteredClaimNames.Name).Value);
        Assert.Equal(AppPolicies.RolePelajar, jwt.GetClaim("role").Value);
        Assert.True(Guid.TryParse(jwt.GetClaim(JwtRegisteredClaimNames.Jti).Value, out _));
    }

    [Fact]
    public async Task ValidateToken_RejectsTamperedWrongKeyWrongIssuerWrongAudienceAndExpired()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        JwtTokenService service = CreateService(now, expireMinutes: 60);
        GeneratedToken valid = service.GenerateToken(Guid.NewGuid(), "Siti", AppPolicies.RoleAdmin);
        JsonWebTokenHandler handler = new();

        string tampered = valid.Token[..^2] + (valid.Token.EndsWith("A") ? "BB" : "AA");
        Assert.False((await handler.ValidateTokenAsync(tampered, CreateValidationParameters(Secret, Issuer, Audience))).IsValid);
        Assert.False((await handler.ValidateTokenAsync(valid.Token, CreateValidationParameters("different-secret-key-at-least-64-characters-long-for-testing-only!!", Issuer, Audience))).IsValid);
        Assert.False((await handler.ValidateTokenAsync(valid.Token, CreateValidationParameters(Secret, "WrongIssuer", Audience))).IsValid);
        Assert.False((await handler.ValidateTokenAsync(valid.Token, CreateValidationParameters(Secret, Issuer, "WrongAudience"))).IsValid);

        JwtTokenService expiredService = CreateService(now.AddHours(-2), expireMinutes: 30);
        GeneratedToken expired = expiredService.GenerateToken(Guid.NewGuid(), "Siti", AppPolicies.RoleAdmin);
        Assert.False((await handler.ValidateTokenAsync(expired.Token, CreateValidationParameters(Secret, Issuer, Audience))).IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void GenerateToken_BlankRole_ThrowsArgumentException(string role)
    {
        JwtTokenService service = CreateService(DateTimeOffset.UtcNow, expireMinutes: 30);
        Assert.Throws<ArgumentException>(() => service.GenerateToken(Guid.NewGuid(), "Ali", role));
    }

    private static JwtTokenService CreateService(DateTimeOffset now, int expireMinutes)
    {
        JwtOptions options = new()
        {
            SecretKey = Secret,
            Issuer = Issuer,
            Audience = Audience,
            ExpireMinutes = expireMinutes
        };
        return new JwtTokenService(Options.Create(options), new FixedTimeProvider(now));
    }

    private static TokenValidationParameters CreateValidationParameters(string secret, string issuer, string audience)
    {
        return new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = issuer,
            ValidateAudience = true,
            ValidAudience = audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
            ValidateLifetime = true,
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ClockSkew = TimeSpan.FromSeconds(5)
        };
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
