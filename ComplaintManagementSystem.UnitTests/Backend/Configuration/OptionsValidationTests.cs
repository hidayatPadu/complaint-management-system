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
    [InlineData("https://localhost:7174/")]
    [InlineData("https://localhost:7174/api")]
    [InlineData("ftp://localhost:7174")]
    [InlineData("not-a-uri")]
    public void CorsOptions_InvalidOrigin_FailsValidation(string origin)
    {
        CorsOptions options = new() { AllowedOrigins = [origin] };
        Assert.False(Validate(options, out List<ValidationResult> results));
        Assert.NotEmpty(results);
    }

    [Fact]
    public void ReverseProxyOptions_EnabledWithoutTrustedProxyOrNetwork_FailsValidation()
    {
        ReverseProxyOptions options = new() { Enabled = true, KnownProxies = [], KnownNetworks = [] };
        Assert.False(Validate(options, out _));
    }

    [Fact]
    public void ReverseProxyOptions_EnabledWithValidCidr_PassesValidation()
    {
        ReverseProxyOptions options = new()
        {
            Enabled = true,
            ForwardLimit = 1,
            KnownNetworks = ["10.0.0.0/8"]
        };

        Assert.True(Validate(options, out _));
    }

    [Fact]
    public void FileStorageOptions_MaxMultipartRequestBytes_IncludesOverhead()
    {
        FileStorageOptions options = new() { MaxFileSizeBytes = 5 * 1024 * 1024 };
        Assert.Equal(6 * 1024 * 1024, options.MaxMultipartRequestBytes);
    }

    private static bool Validate(object instance, out List<ValidationResult> results)
    {
        ValidationContext context = new(instance);
        results = [];
        return Validator.TryValidateObject(instance, context, results, validateAllProperties: true);
    }
}

