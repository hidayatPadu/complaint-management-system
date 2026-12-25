using ComplaintManagementSystem.Backend.Models.Common;
using Xunit;

namespace ComplaintManagementSystem.UnitTests.Backend.Models;

public sealed class KeysetCursorTests
{
    [Fact]
    public void EncodeAndTryDecode_RoundTripsExactUtcTimestampAndGuid()
    {
        DateTime createdAtUtc = new(2026, 12, 25, 10, 30, 45, 123, DateTimeKind.Utc);
        Guid id = Guid.CreateVersion7();

        string encoded = KeysetCursor.Encode(createdAtUtc, id);
        bool decoded = KeysetCursor.TryDecode(encoded, out DateTime parsedTime, out Guid parsedId);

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
    [InlineData("!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!")]
    public void TryDecode_InvalidCursor_ReturnsFalse(string? rawCursor)
    {
        Assert.False(KeysetCursor.TryDecode(rawCursor, out _, out _));
    }

    [Fact]
    public void TryDecode_EmptyGuidPayload_ReturnsFalse()
    {
        string emptyGuidCursor = KeysetCursor.Encode(DateTime.UtcNow, Guid.Empty);
        Assert.False(KeysetCursor.TryDecode(emptyGuidCursor, out _, out _));
    }
}

