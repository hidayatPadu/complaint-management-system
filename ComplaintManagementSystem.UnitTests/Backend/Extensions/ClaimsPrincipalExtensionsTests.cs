using System.Security.Claims;
using ComplaintManagementSystem.Backend.Extensions;
using Microsoft.IdentityModel.JsonWebTokens;
using Xunit;

namespace ComplaintManagementSystem.UnitTests.Backend.Extensions;

public sealed class ClaimsPrincipalExtensionsTests
{
    [Fact]
    public void TryGetUserId_ValidSubClaim_ReturnsTrueAndGuid()
    {
        Guid expected = Guid.CreateVersion7();
        ClaimsPrincipal principal = new(new ClaimsIdentity(
        [
            new Claim(JwtRegisteredClaimNames.Sub, expected.ToString())
        ], "Bearer"));

        bool ok = principal.TryGetUserId(out Guid actual);

        Assert.True(ok);
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("bukan-guid")]
    public void TryGetUserId_MissingEmptyOrInvalidClaim_ReturnsFalse(string? subValue)
    {
        List<Claim> claims = subValue is null
            ? []
            : [new Claim(JwtRegisteredClaimNames.Sub, subValue)];
        ClaimsPrincipal principal = new(new ClaimsIdentity(claims, "Bearer"));

        bool ok = principal.TryGetUserId(out Guid actual);

        Assert.False(ok);
        Assert.Equal(Guid.Empty, actual);
    }
}

