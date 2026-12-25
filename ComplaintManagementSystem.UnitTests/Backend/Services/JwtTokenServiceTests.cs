using ComplaintManagementSystem.Backend.Configuration;
using ComplaintManagementSystem.Backend.Models.Common;
using ComplaintManagementSystem.Backend.Services;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Xunit;

namespace ComplaintManagementSystem.UnitTests.Backend.Services;

public sealed class JwtTokenServiceTests
{
    [Fact]
    public void GenerateToken_ProducesValidHs256JwtWithExpectedClaims()
    {
        DateTimeOffset fixedNow = new(2026, 12, 25, 4, 0, 0, TimeSpan.Zero);
        JwtOptions options = new()
        {
            SecretKey = "unit-test-only-hmac-sha256-secret-key-at-least-64-characters-long!",
            Issuer = "ComplaintManagementSystem",
            Audience = "ComplaintManagementSystemUsers",
            ExpireMinutes = 45
        };

        JwtTokenService service = new(Options.Create(options), new FixedTimeProvider(fixedNow));
        Guid userId = Guid.CreateVersion7(fixedNow);

        GeneratedToken result = service.GenerateToken(userId, "Ali Bin Abu", AppPolicies.RolePelajar);

        Assert.False(string.IsNullOrWhiteSpace(result.Token));
        Assert.Equal(fixedNow.UtcDateTime.AddMinutes(45), result.ExpiresAtUtc);

        JsonWebTokenHandler handler = new();
        JsonWebToken jwt = handler.ReadJsonWebToken(result.Token);

        Assert.Equal("HS256", jwt.Alg);
        Assert.Equal(options.Issuer, jwt.Issuer);
        Assert.Contains(options.Audience, jwt.Audiences);
        Assert.Equal(userId.ToString(), jwt.Subject);
        Assert.Equal("Ali Bin Abu", jwt.GetClaim(JwtRegisteredClaimNames.Name).Value);
        Assert.Equal(AppPolicies.RolePelajar, jwt.GetClaim("role").Value);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}

