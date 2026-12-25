using System.Net;
using System.Text;
using ComplaintManagementSystem.Frontend.Models.Common;
using ComplaintManagementSystem.Frontend.Services;
using Xunit;

namespace ComplaintManagementSystem.UnitTests.Frontend.Services;

public sealed class ApiErrorParserTests
{
    [Fact]
    public async Task ParseErrorAsync_ValidationProblem_ExtractsFieldErrors()
    {
        using HttpResponseMessage response = new(HttpStatusCode.BadRequest)
        {
            Content = new StringContent(
                """{"title":"One or more validation errors occurred.","errors":{"description":["Penerangan aduan wajib diisi."]}}""",
                Encoding.UTF8,
                "application/problem+json")
        };

        ApiResult<string> result = await ApiErrorParser.ParseErrorAsync<string>(response, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(HttpStatusCode.BadRequest, result.StatusCode);
        Assert.True(result.FieldErrors.ContainsKey("description"));
        Assert.Contains("Penerangan aduan wajib diisi.", result.FieldErrors["description"]);
    }

    [Fact]
    public async Task ParseErrorAsync_TooManyRequests_ReadsJsonAndRetryAfter()
    {
        using HttpResponseMessage response = new(HttpStatusCode.TooManyRequests)
        {
            Content = new StringContent(
                """{"title":"Terlalu banyak permintaan","detail":"Sila tunggu 42 saat.","status":429,"retryAfterSeconds":42}""",
                Encoding.UTF8,
                "application/json")
        };
        response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(42));

        ApiResult<string> result = await ApiErrorParser.ParseErrorAsync<string>(response, CancellationToken.None);

        Assert.True(result.IsRateLimited);
        Assert.Equal(42, result.RetryAfterSeconds);
        Assert.Equal("Sila tunggu 42 saat.", result.ErrorMessage);
    }

    [Fact]
    public async Task ParseErrorAsync_ServiceUnavailable_ReadsRetryAfterHeader()
    {
        using HttpResponseMessage response = new(HttpStatusCode.ServiceUnavailable);
        response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(5));

        ApiResult<string> result = await ApiErrorParser.ParseErrorAsync<string>(response, CancellationToken.None);

        Assert.True(result.IsServiceUnavailable);
        Assert.Equal(5, result.RetryAfterSeconds);
    }
}

