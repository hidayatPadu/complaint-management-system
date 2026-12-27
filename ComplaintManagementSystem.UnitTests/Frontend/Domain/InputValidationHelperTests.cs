using ComplaintManagementSystem.Frontend.Domain;
using Xunit;

namespace ComplaintManagementSystem.UnitTests.Frontend.Domain;

public sealed class InputValidationHelperTests
{
    [Theory]
    [InlineData("S20260001", true)]
    [InlineData("AB-12_34", true)]
    [InlineData("AB", false)]
    [InlineData("S2026 001", false)]
    [InlineData("S2026@001", false)]
    [InlineData("", false)]
    public void ValidateNoMatrik_ChecksLengthAndCharacters(string input, bool expectedValid)
    {
        Assert.Equal(expectedValid, InputValidationHelper.ValidateNoMatrik(input) is null);
    }

    [Theory]
    [InlineData("pelajar@universiti.edu.my", true)]
    [InlineData("invalid-email", false)]
    [InlineData("a@b..com", false)]
    [InlineData("a b@domain.com", false)]
    [InlineData("@domain.com", false)]
    [InlineData("a@domain.", false)]
    [InlineData("a@b@domain.com", false)]
    public void ValidateEmail_ChecksFormat(string input, bool expectedValid)
    {
        Assert.Equal(expectedValid, InputValidationHelper.ValidateEmail(input) is null);
    }

    [Fact]
    public void ValidateNama_ChecksLength()
    {
        Assert.Null(InputValidationHelper.ValidateNama("Ali"));
        Assert.NotNull(InputValidationHelper.ValidateNama("A"));
        Assert.NotNull(InputValidationHelper.ValidateNama(new string('A', 151)));
    }

    [Fact]
    public void ValidateDateOfBirth_EnforcesExactAgeRange15To100()
    {
        DateOnly today = new(2026, 12, 27);

        Assert.Null(InputValidationHelper.ValidateDateOfBirth(today.AddYears(-15), today));
        Assert.Null(InputValidationHelper.ValidateDateOfBirth(today.AddYears(-100), today));
        Assert.NotNull(InputValidationHelper.ValidateDateOfBirth(today.AddYears(-14), today));
        Assert.NotNull(InputValidationHelper.ValidateDateOfBirth(today.AddYears(-101), today));
        Assert.NotNull(InputValidationHelper.ValidateDateOfBirth(null, today));
    }

    [Theory]
    [InlineData("Strong!123", true)]
    [InlineData("Sh0!t", false)]
    [InlineData("weakpass", false)]
    [InlineData("ALLUPPER!1", false)]
    [InlineData("alllower!1", false)]
    [InlineData("NoSymbol123", false)]
    [InlineData("NoDigit!abc", false)]
    public void ValidateStrongPassword_ChecksComplexity(string password, bool expectedValid)
    {
        Assert.Equal(expectedValid, InputValidationHelper.ValidateStrongPassword(password) is null);
    }

    [Fact]
    public void ValidateStrongPassword_RejectsOver128Chars()
    {
        Assert.NotNull(InputValidationHelper.ValidateStrongPassword("Aa1!" + new string('x', 125)));
    }

    [Fact]
    public void ValidateImageFile_ChecksSizeTypeAndExtensionFallback()
    {
        Assert.Null(InputValidationHelper.ValidateImageFile("bukti.png", "image/png", 1024));
        Assert.Null(InputValidationHelper.ValidateImageFile("FOTO.WEBP", "", 1024));
        Assert.Null(InputValidationHelper.ValidateImageFile("foto.jpg", "image/jpeg", 5 * 1024 * 1024));
        Assert.NotNull(InputValidationHelper.ValidateImageFile("kosong.png", "image/png", 0));
        Assert.NotNull(InputValidationHelper.ValidateImageFile("besar.png", "image/png", (5 * 1024 * 1024) + 1));
        Assert.NotNull(InputValidationHelper.ValidateImageFile("script.pdf", "application/pdf", 1024));
    }

    [Theory]
    [InlineData(512, "512 B")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(2048, "2 KB")]
    [InlineData(5 * 1024 * 1024, "5 MB")]
    public void FormatFileSize_FormatsReadableUnits(long bytes, string expected)
    {
        Assert.Equal(expected, InputValidationHelper.FormatFileSize(bytes));
    }
}
