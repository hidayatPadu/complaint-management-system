using System.Net;
using System.Net.Http.Headers;
using System.Text;
using ComplaintManagementSystem.Frontend.Models.Common;
using ComplaintManagementSystem.Frontend.Services;
using Xunit;

namespace ComplaintManagementSystem.UnitTests.Frontend.Services;

public sealed class ApiErrorParserTests
{
    [Fact]
    public async Task ParseErrorAsync_ValidationProblem_ExtractsMultipleFieldErrors()
    {
        using HttpResponseMessage response = new(HttpStatusCode.BadRequest)
        {
            Content = new StringContent(
                """{"title":"Validation failed","errors":{"description":["Wajib diisi."],"gambar":["Format salah."]}}""",
                Encoding.UTF8,
                "application/problem+json")
        };

        ApiResult<string> result = await ApiErrorParser.ParseErrorAsync<string>(response, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(HttpStatusCode.BadRequest, result.StatusCode);
        Assert.Equal(2, result.FieldErrors.Count);
        Assert.Contains("Wajib diisi.", result.FieldErrors["description"]);
        Assert.Contains("Format salah.", result.FieldErrors["gambar"]);
    }

    [Fact]
    public async Task ParseErrorAsync_ConflictAndUnauthorized_ExtractDetailOrFallback()
    {
        using HttpResponseMessage conflict = new(HttpStatusCode.Conflict)
        {
            Content = new StringContent("""{"title":"Konflik","detail":"Aduan telah diubah."}""", Encoding.UTF8, "application/problem+json")
        };
        ApiResult<string> conflictResult = await ApiErrorParser.ParseErrorAsync<string>(conflict, CancellationToken.None);
        Assert.True(conflictResult.IsConflict);
        Assert.Equal("Aduan telah diubah.", conflictResult.ErrorMessage);

        using HttpResponseMessage unauth = new(HttpStatusCode.Unauthorized);
        ApiResult<string> unauthResult = await ApiErrorParser.ParseErrorAsync<string>(unauth, CancellationToken.None);
        Assert.True(unauthResult.IsUnauthorized);
        Assert.False(string.IsNullOrWhiteSpace(unauthResult.ErrorMessage));
    }

    [Fact]
    public async Task ParseErrorAsync_TooManyRequests_ReadsJsonDeltaOrDateRetryAfter()
    {
        using HttpResponseMessage jsonRes = new(HttpStatusCode.TooManyRequests)
        {
            Content = new StringContent(
                """{"title":"Terlalu banyak permintaan","detail":"Sila tunggu 42 saat.","status":429,"retryAfterSeconds":42}""",
                Encoding.UTF8,
                "application/json")
        };
        ApiResult<string> jsonResult = await ApiErrorParser.ParseErrorAsync<string>(jsonRes, CancellationToken.None);
        Assert.True(jsonResult.IsRateLimited);
        Assert.Equal(42, jsonResult.RetryAfterSeconds);
        Assert.Equal("Sila tunggu 42 saat.", jsonResult.ErrorMessage);

        using HttpResponseMessage dateRes = new(HttpStatusCode.TooManyRequests);
        dateRes.Headers.RetryAfter = new RetryConditionHeaderValue(DateTimeOffset.UtcNow.AddSeconds(30));
        ApiResult<string> dateResult = await ApiErrorParser.ParseErrorAsync<string>(dateRes, CancellationToken.None);
        Assert.True(dateResult.IsRateLimited);
        Assert.InRange(dateResult.RetryAfterSeconds!.Value, 25, 35);
    }

    [Fact]
    public async Task ParseErrorAsync_ServiceUnavailableForbiddenNotFound413AndHtml500()
    {
        using HttpResponseMessage unavailable = new(HttpStatusCode.ServiceUnavailable);
        unavailable.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(5));
        ApiResult<string> uRes = await ApiErrorParser.ParseErrorAsync<string>(unavailable, CancellationToken.None);
        Assert.True(uRes.IsServiceUnavailable);
        Assert.Equal(5, uRes.RetryAfterSeconds);

        using HttpResponseMessage forbidden = new(HttpStatusCode.Forbidden);
        Assert.True((await ApiErrorParser.ParseErrorAsync<string>(forbidden, CancellationToken.None)).IsForbidden);

        using HttpResponseMessage notFound = new(HttpStatusCode.NotFound);
        Assert.True((await ApiErrorParser.ParseErrorAsync<string>(notFound, CancellationToken.None)).IsNotFound);

        using HttpResponseMessage tooLarge = new(HttpStatusCode.RequestEntityTooLarge);
        ApiResult<string> lRes = await ApiErrorParser.ParseErrorAsync<string>(tooLarge, CancellationToken.None);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, lRes.StatusCode);

        using HttpResponseMessage html500 = new(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent("<html><body>Error</body></html>", Encoding.UTF8, "text/html")
        };
        ApiResult<string> sRes = await ApiErrorParser.ParseErrorAsync<string>(html500, CancellationToken.None);
        Assert.Contains("500", sRes.ErrorMessage);
    }
}
