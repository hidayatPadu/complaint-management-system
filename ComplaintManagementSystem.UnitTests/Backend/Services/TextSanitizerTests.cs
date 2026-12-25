using ComplaintManagementSystem.Backend.Services;
using Xunit;

namespace ComplaintManagementSystem.UnitTests.Backend.Services;

public sealed class TextSanitizerTests
{
    [Fact]
    public void HasDisallowedCharacters_AllowsZwjZwnjAndSoftHyphen()
    {
        Assert.False(TextSanitizer.HasDisallowedCharacters("\uD83D\uDC68\u200D\uD83D\uDC69\u200D\uD83D\uDC67 Lampu rosak"));
        Assert.False(TextSanitizer.HasDisallowedCharacters("teks\u200Cbiasa\u00ADsambung"));
    }

    [Theory]
    [InlineData("\u202E")]
    [InlineData("\u2066")]
    [InlineData("\u200B")]
    [InlineData("\u061C")]
    [InlineData("\uFEFF")]
    [InlineData("abc\0def")]
    public void HasDisallowedCharacters_RejectsDangerousControlAndBidiChars(string value)
    {
        Assert.True(TextSanitizer.HasDisallowedCharacters(value, allowMultiline: true));
    }

    [Fact]
    public void HasDisallowedCharacters_MultilineFlagControlsNewlines()
    {
        Assert.False(TextSanitizer.HasDisallowedCharacters("baris 1\r\nbaris 2\tOK", allowMultiline: true));
        Assert.True(TextSanitizer.HasDisallowedCharacters("baris 1\nbaris 2", allowMultiline: false));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   \t\r\n  ")]
    [InlineData("\u200D\u200D")]
    [InlineData("\u200C\u00AD")]
    [InlineData("\u2800\u3164\uFFA0")]
    [InlineData("\u115F\u1160")]
    public void HasVisibleContent_InvisibleOnly_ReturnsFalse(string value)
    {
        Assert.False(TextSanitizer.HasVisibleContent(value));
    }

    [Theory]
    [InlineData("A")]
    [InlineData("Lampu rosak")]
    [InlineData("\uD83D\uDC68\u200D\uD83D\uDC69\u200D\uD83D\uDC67")]
    [InlineData("\u200DHello\u200C")]
    public void HasVisibleContent_VisibleTextOrEmoji_ReturnsTrue(string value)
    {
        Assert.True(TextSanitizer.HasVisibleContent(value));
    }
}

