using ComplaintManagementSystem.Frontend.Configuration;
using Xunit;

namespace ComplaintManagementSystem.UnitTests.Frontend.Configuration;

public sealed class ApiOptionsTests
{
    [Theory]
    [InlineData("https://localhost:7007", "https://localhost:5067/", "https://localhost:7007/")]
    [InlineData("https://localhost:7007/", "https://localhost:5067/", "https://localhost:7007/")]
    [InlineData("", "https://localhost:5067", "https://localhost:5067/")]
    [InlineData("   ", "https://localhost:5067/", "https://localhost:5067/")]
    public void ResolveBaseUri_NormalizesTrailingSlashAndFallback(
        string baseUrl,
        string fallback,
        string expected)
    {
        ApiOptions options = new() { BaseUrl = baseUrl };
        Assert.Equal(expected, options.ResolveBaseUri(fallback).AbsoluteUri);
    }

    [Fact]
    public void ResolveBaseUri_InvalidUri_ThrowsInvalidOperationException()
    {
        ApiOptions options = new() { BaseUrl = "bukan-url" };
        Assert.Throws<InvalidOperationException>(() => options.ResolveBaseUri("https://localhost:5067/"));
    }
}

