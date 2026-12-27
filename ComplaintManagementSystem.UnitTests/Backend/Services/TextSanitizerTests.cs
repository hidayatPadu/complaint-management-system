using ComplaintManagementSystem.Backend.Services;
using Xunit;

namespace ComplaintManagementSystem.UnitTests.Backend.Services;

public sealed class TextSanitizerTests
{
    [Fact]
    public void HasDisallowedCharacters_AllowsNormalUnicodeAndZwjZwnjSoftHyphen()
    {
        Assert.False(TextSanitizer.HasDisallowedCharacters("Lampu di blok V5D berkelip."));
        Assert.False(TextSanitizer.HasDisallowedCharacters("مرحبا بالعالم — شكرا"));
        Assert.False(TextSanitizer.HasDisallowedCharacters("\uD83D\uDC68\u200D\uD83D\uDC69\u200D\uD83D\uDC67 Lampu rosak"));
        Assert.False(TextSanitizer.HasDisallowedCharacters("teks\u200Cbiasa\u00ADsambung"));
    }

    [Theory]
    [InlineData("\u061C")]
    [InlineData("\u200B")]
    [InlineData("\u200E")]
    [InlineData("\u200F")]
    [InlineData("\u202A")]
    [InlineData("\u202B")]
    [InlineData("\u202C")]
    [InlineData("\u202D")]
    [InlineData("\u202E")]
    [InlineData("\u2060")]
    [InlineData("\u2066")]
    [InlineData("\u2067")]
    [InlineData("\u2068")]
    [InlineData("\u2069")]
    [InlineData("\uFEFF")]
    [InlineData("abc\0def")]
    [InlineData("bell\u0007char")]
    [InlineData("esc\u001Fchar")]
    public void HasDisallowedCharacters_RejectsDangerousControlAndBidiChars(string value)
    {
        Assert.True(TextSanitizer.HasDisallowedCharacters(value, allowMultiline: true));
    }

    [Fact]
    public void HasDisallowedCharacters_MultilineFlagControlsNewlinesAndTabs()
    {
        Assert.False(TextSanitizer.HasDisallowedCharacters("baris 1\r\nbaris 2\tOK", allowMultiline: true));
        Assert.True(TextSanitizer.HasDisallowedCharacters("baris 1\nbaris 2", allowMultiline: false));
        Assert.True(TextSanitizer.HasDisallowedCharacters("baris 1\rbaris 2", allowMultiline: false));
        Assert.True(TextSanitizer.HasDisallowedCharacters("kolum\t1", allowMultiline: false));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   \t\r\n  ")]
    [InlineData("\u200D\u200D")]
    [InlineData("\u200C\u00AD")]
    [InlineData("\u2800\u3164\uFFA0")]
    [InlineData("\u115F\u1160")]
    [InlineData("\u0301\uFE0F")]
    [InlineData("\u00A0\u2003\u2028\u2029")]
    public void HasVisibleContent_InvisibleOnly_ReturnsFalse(string value)
    {
        Assert.False(TextSanitizer.HasVisibleContent(value));
    }

    [Theory]
    [InlineData("A")]
    [InlineData("Lampu rosak")]
    [InlineData("e\u0301")]
    [InlineData("\uD83D\uDC68\u200D\uD83D\uDC69\u200D\uD83D\uDC67")]
    [InlineData("\u200DHello\u200C")]
    public void HasVisibleContent_VisibleTextOrEmoji_ReturnsTrue(string value)
    {
        Assert.True(TextSanitizer.HasVisibleContent(value));
    }
}
