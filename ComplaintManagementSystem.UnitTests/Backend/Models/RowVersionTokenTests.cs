using ComplaintManagementSystem.Backend.Models.Common;
using Xunit;

namespace ComplaintManagementSystem.UnitTests.Backend.Models;

public sealed class RowVersionTokenTests
{
    [Fact]
    public void EncodeAndTryDecode_RoundTripsEightByteVersion()
    {
        byte[] original = [0x00, 0x00, 0x00, 0x00, 0x00, 0x01, 0x2A, 0xBC];

        string encoded = RowVersionToken.Encode(original);
        bool ok = RowVersionToken.TryDecode(encoded, out byte[] decoded);

        Assert.True(ok);
        Assert.Equal(original, decoded);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-base64!!!")]
    [InlineData("AQIDBA==")] // hanya 4 bait
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA==")] // terlalu panjang
    public void TryDecode_InvalidToken_ReturnsFalse(string? rawToken)
    {
        Assert.False(RowVersionToken.TryDecode(rawToken, out _));
    }
}

