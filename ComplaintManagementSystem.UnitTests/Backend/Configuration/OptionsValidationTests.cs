using System.ComponentModel.DataAnnotations;
using ComplaintManagementSystem.Backend.Configuration;
using Xunit;

namespace ComplaintManagementSystem.UnitTests.Backend.Configuration;

public sealed class OptionsValidationTests
{
    [Fact]
    public void CorsOptions_ValidOrigins_PassValidation()
    {
        CorsOptions options = new()
        {
            AllowedOrigins = ["https://localhost:7174", "http://localhost:5067", "https://aduan.universiti.edu.my"]
        };

        Assert.True(Validate(options, out _));
    }

    [Theory]
    [InlineData("*")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("https://localhost:7174/")]
    [InlineData("https://localhost:7174/api")]
    [InlineData("https://localhost:7174?x=1")]
    [InlineData("https://localhost:7174#hash")]
    [InlineData("https://user:pass@localhost:7174")]
    [InlineData("ftp://localhost:7174")]
    [InlineData("not-a-uri")]
    public void CorsOptions_InvalidOrigin_FailsValidation(string origin)
    {
        CorsOptions options = new() { AllowedOrigins = [origin] };
        Assert.False(Validate(options, out List<ValidationResult> results));
        Assert.NotEmpty(results);
    }

    [Fact]
    public void ReverseProxyOptions_DisabledWithEmptyLists_PassesValidation()
    {
        ReverseProxyOptions options = new() { Enabled = false, KnownProxies = [], KnownNetworks = [] };
        Assert.True(Validate(options, out _));
    }

    [Fact]
    public void ReverseProxyOptions_EnabledWithoutTrustedProxyOrNetwork_FailsValidation()
    {
        ReverseProxyOptions options = new() { Enabled = true, KnownProxies = [], KnownNetworks = [] };
        Assert.False(Validate(options, out _));
    }

    [Fact]
    public void ReverseProxyOptions_InvalidIpCidrOrForwardLimit_FailsValidation()
    {
        Assert.False(Validate(new ReverseProxyOptions { Enabled = true, KnownProxies = ["bad-ip"] }, out _));
        Assert.False(Validate(new ReverseProxyOptions { Enabled = true, KnownNetworks = ["999.0.0.0/8"] }, out _));
        Assert.False(Validate(new ReverseProxyOptions { Enabled = true, KnownProxies = ["127.0.0.1"], ForwardLimit = 0 }, out _));
        Assert.False(Validate(new ReverseProxyOptions { Enabled = true, KnownProxies = ["127.0.0.1"], ForwardLimit = 11 }, out _));
    }

    [Fact]
    public void ReverseProxyOptions_EnabledWithValidIpAndCidr_PassesValidation()
    {
        ReverseProxyOptions options = new()
        {
            Enabled = true,
            ForwardLimit = 2,
            KnownProxies = ["127.0.0.1"],
            KnownNetworks = ["10.0.0.0/8"]
        };

        Assert.True(Validate(options, out _));
    }

    [Fact]
    public void JwtOptions_ValidAndInvalidConfigurations()
    {
        JwtOptions valid = new()
        {
            SecretKey = "12345678901234567890123456789012",
            Issuer = "ComplaintManagementSystem",
            Audience = "Users",
            ExpireMinutes = 60
        };
        Assert.True(Validate(valid, out _));

        Assert.False(Validate(new JwtOptions { SecretKey = "", Issuer = "a", Audience = "b", ExpireMinutes = 60 }, out _));
        Assert.False(Validate(new JwtOptions { SecretKey = "too-short", Issuer = "a", Audience = "b", ExpireMinutes = 60 }, out _));
        Assert.False(Validate(new JwtOptions { SecretKey = "12345678901234567890123456789012", Issuer = "", Audience = "b", ExpireMinutes = 60 }, out _));
        Assert.False(Validate(new JwtOptions { SecretKey = "12345678901234567890123456789012", Issuer = "a", Audience = "", ExpireMinutes = 60 }, out _));
        Assert.False(Validate(new JwtOptions { SecretKey = "12345678901234567890123456789012", Issuer = "a", Audience = "b", ExpireMinutes = 0 }, out _));
        Assert.False(Validate(new JwtOptions { SecretKey = "12345678901234567890123456789012", Issuer = "a", Audience = "b", ExpireMinutes = 1441 }, out _));
    }

    [Fact]
    public void FileStorageOptions_ValidatesBoundsAndComputesMultipartLimit()
    {
        FileStorageOptions valid = new() { MaxFileSizeBytes = 5 * 1024 * 1024 };
        Assert.True(Validate(valid, out _));
        Assert.Equal(6 * 1024 * 1024, valid.MaxMultipartRequestBytes);

        Assert.False(Validate(new FileStorageOptions { RootPath = "" }, out _));
        Assert.False(Validate(new FileStorageOptions { MaxFileSizeBytes = 512 }, out _));
        Assert.False(Validate(new FileStorageOptions { MaxFileSizeBytes = 25 * 1024 * 1024 }, out _));
        Assert.False(Validate(new FileStorageOptions { MaxConcurrentOperations = 0 }, out _));
        Assert.False(Validate(new FileStorageOptions { MaxConcurrentOperations = 65 }, out _));
        Assert.False(Validate(new FileStorageOptions { ConcurrencyAcquireTimeoutMs = 50 }, out _));
        Assert.False(Validate(new FileStorageOptions { ConcurrencyAcquireTimeoutMs = 40000 }, out _));
    }

    private static bool Validate(object instance, out List<ValidationResult> results)
    {
        ValidationContext context = new(instance);
        results = [];
        return Validator.TryValidateObject(instance, context, results, validateAllProperties: true);
    }
}
