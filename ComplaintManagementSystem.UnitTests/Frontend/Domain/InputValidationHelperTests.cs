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
    public void ValidateNoMatrik_ChecksLengthAndCharacters(string input, bool expectedValid)
    {
        Assert.Equal(expectedValid, InputValidationHelper.ValidateNoMatrik(input) is null);
    }

    [Theory]
    [InlineData("pelajar@universiti.edu.my", true)]
    [InlineData("invalid-email", false)]
    [InlineData("a@b..com", false)]
    [InlineData("a b@domain.com", false)]
    public void ValidateEmail_ChecksFormat(string input, bool expectedValid)
    {
        Assert.Equal(expectedValid, InputValidationHelper.ValidateEmail(input) is null);
    }

    [Fact]
    public void ValidateDateOfBirth_EnforcesAgeRange15To100()
    {
        DateOnly today = new(2026, 12, 25);

        Assert.Null(InputValidationHelper.ValidateDateOfBirth(new DateOnly(2006, 5, 1), today));
        Assert.NotNull(InputValidationHelper.ValidateDateOfBirth(today.AddYears(-14), today));
        Assert.NotNull(InputValidationHelper.ValidateDateOfBirth(today.AddYears(-101), today));
        Assert.NotNull(InputValidationHelper.ValidateDateOfBirth(null, today));
    }

    [Theory]
    [InlineData("Strong!123", true)]
    [InlineData("weakpass", false)]
    [InlineData("ALLUPPER!1", false)]
    [InlineData("NoSymbol123", false)]
    public void ValidateStrongPassword_ChecksComplexity(string password, bool expectedValid)
    {
        Assert.Equal(expectedValid, InputValidationHelper.ValidateStrongPassword(password) is null);
    }

    [Fact]
    public void ValidateImageFile_ChecksSizeTypeAndExtension()
    {
        Assert.Null(InputValidationHelper.ValidateImageFile("bukti.png", "image/png", 1024));
        Assert.Null(InputValidationHelper.ValidateImageFile("foto.jpg", "image/jpeg", 5 * 1024 * 1024));
        Assert.NotNull(InputValidationHelper.ValidateImageFile("kosong.png", "image/png", 0));
        Assert.NotNull(InputValidationHelper.ValidateImageFile("besar.png", "image/png", (5 * 1024 * 1024) + 1));
        Assert.NotNull(InputValidationHelper.ValidateImageFile("script.pdf", "application/pdf", 1024));
    }

    [Theory]
    [InlineData(512, "512 B")]
    [InlineData(2048, "2 KB")]
    [InlineData(5 * 1024 * 1024, "5 MB")]
    public void FormatFileSize_FormatsReadableUnits(long bytes, string expected)
    {
        Assert.Equal(expected, InputValidationHelper.FormatFileSize(bytes));
    }
}

