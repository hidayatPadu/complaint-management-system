using System.Buffers.Binary;
using System.Buffers.Text;
using ComplaintManagementSystem.Backend.Models.Common;
using Xunit;

namespace ComplaintManagementSystem.UnitTests.Backend.Models;

public sealed class KeysetCursorTests
{
    [Fact]
    public void EncodeAndTryDecode_RoundTripsExactUtcTimestampAndGuid()
    {
        DateTime createdAtUtc = new(2026, 12, 27, 10, 30, 45, 123, DateTimeKind.Utc);
        Guid id = Guid.CreateVersion7();

        string encoded = KeysetCursor.Encode(createdAtUtc, id);
        bool decoded = KeysetCursor.TryDecode($"  {encoded}  ", out DateTime parsedTime, out Guid parsedId);

        Assert.True(decoded);
        Assert.Equal(createdAtUtc, parsedTime);
        Assert.Equal(DateTimeKind.Utc, parsedTime.Kind);
        Assert.Equal(id, parsedId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("short")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]   // 31 aksara
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")] // 33 aksara
    [InlineData("!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!")]  // 32 aksara bukan Base64Url
    public void TryDecode_InvalidCursor_ReturnsFalseWithoutThrowing(string? rawCursor)
    {
        Assert.False(KeysetCursor.TryDecode(rawCursor, out _, out _));
    }

    [Fact]
    public void TryDecode_EmptyGuidOrOutOfRangeTicks_ReturnsFalse()
    {
        string emptyGuidCursor = KeysetCursor.Encode(DateTime.UtcNow, Guid.Empty);
        Assert.False(KeysetCursor.TryDecode(emptyGuidCursor, out _, out _));

        byte[] negativeTickPayload = new byte[24];
        BinaryPrimitives.WriteInt64BigEndian(negativeTickPayload.AsSpan(0, 8), -100L);
        Guid.CreateVersion7().TryWriteBytes(negativeTickPayload.AsSpan(8, 16), bigEndian: true, out _);
        Assert.False(KeysetCursor.TryDecode(Base64Url.EncodeToString(negativeTickPayload), out _, out _));

        byte[] overflowTickPayload = new byte[24];
        BinaryPrimitives.WriteInt64BigEndian(overflowTickPayload.AsSpan(0, 8), DateTime.MaxValue.Ticks + 1L);
        Guid.CreateVersion7().TryWriteBytes(overflowTickPayload.AsSpan(8, 16), bigEndian: true, out _);
        Assert.False(KeysetCursor.TryDecode(Base64Url.EncodeToString(overflowTickPayload), out _, out _));
    }
}
