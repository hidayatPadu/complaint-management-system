using ComplaintManagementSystem.Backend.Models.Common;
using Xunit;

namespace ComplaintManagementSystem.UnitTests.Backend.Models;

public sealed class RowVersionTokenTests
{
    [Fact]
    public void EncodeAndTryDecode_RoundTripsEightByteVersionWithTrim()
    {
        byte[] original = [0x00, 0x00, 0x00, 0x00, 0x00, 0x01, 0x2A, 0xBC];

        string encoded = RowVersionToken.Encode(original);
        bool ok = RowVersionToken.TryDecode($"  {encoded}  ", out byte[] decoded);

        Assert.True(ok);
        Assert.Equal(original, decoded);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-base64!!!")]
    [InlineData("AQIDBA==")]     // 4 bait
    [InlineData("AQIDBAUGBwgJ")] // 9 bait
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA==")] // >32 aksara
    public void TryDecode_InvalidToken_ReturnsFalse(string? rawToken)
    {
        Assert.False(RowVersionToken.TryDecode(rawToken, out _));
    }

    [Fact]
    public void TryDecode_SevenByteAndEmptyByteBase64_ReturnFalse()
    {
        Assert.False(RowVersionToken.TryDecode(Convert.ToBase64String([]), out _));
        Assert.False(RowVersionToken.TryDecode(Convert.ToBase64String([1, 2, 3, 4, 5, 6, 7]), out _));
    }
}
