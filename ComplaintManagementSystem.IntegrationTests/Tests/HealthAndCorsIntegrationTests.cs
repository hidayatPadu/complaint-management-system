using System.Net;
using System.Text;
using ComplaintManagementSystem.Backend.Configuration;
using ComplaintManagementSystem.Frontend.Models.Common;
using ComplaintManagementSystem.IntegrationTests.Infrastructure;
using Xunit;

namespace ComplaintManagementSystem.IntegrationTests.Tests;

[Collection("BackendSql")]
public sealed class HealthAndCorsIntegrationTests(BackendTestFixture fixture)
{
    [Fact]
    public async Task HealthCheck_ReturnsConnectedViaFrontendClient()
    {
        using FrontendClientBundle frontend = fixture.CreateFrontendClientBundle();

        ApiResult<DatabaseHealthResponseDto> result = await frontend.Health.CheckDatabaseAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal("Connected", result.Value!.Status);
    }

    [Fact]
    public async Task CorsPreflight_AllowsConfiguredOriginAndExposesHeaders()
    {
        using HttpClient client = fixture.CreateRawClient(fixture.NextClientIp());
        using HttpRequestMessage request = new(HttpMethod.Options, "/api/student/aduan");
        request.Headers.Add("Origin", BackendTestFixture.AllowedOrigin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "Authorization,Idempotency-Key");

        using HttpResponseMessage response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.True(response.Headers.TryGetValues("Access-Control-Allow-Origin", out IEnumerable<string>? origins));
        Assert.Equal(BackendTestFixture.AllowedOrigin, origins.Single());
    }

    [Fact]
    public async Task CorsPreflight_RejectsUnconfiguredOrigin()
    {
        using HttpClient client = fixture.CreateRawClient(fixture.NextClientIp());
        using HttpRequestMessage request = new(HttpMethod.Options, "/api/student/aduan");
        request.Headers.Add("Origin", BackendTestFixture.DisallowedOrigin);
        request.Headers.Add("Access-Control-Request-Method", "GET");

        using HttpResponseMessage response = await client.SendAsync(request);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task BreachGuard_ExcludesCompressionOnAuthLoginWithTrailingSlash()
    {
        using HttpClient client = fixture.CreateRawClient(fixture.NextClientIp());
        using StringContent body = new(
            $$"""{"identifier":"{{BackendTestFixture.Student1NoMatrik}}","password":"{{BackendTestFixture.SeedPassword}}"}""",
            Encoding.UTF8,
            "application/json");
        using HttpRequestMessage request = new(HttpMethod.Post, "/api/student/login/") { Content = body };
        request.Headers.TryAddWithoutValidation("Accept-Encoding", "br, gzip");

        using HttpResponseMessage response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(response.Content.Headers.ContentEncoding);
    }

    [Fact]
    public async Task ResponseCompression_CompressesStudentAduanList()
    {
        using HttpClient client = fixture.CreateAuthorizedRawClient(
            fixture.Student1Id,
            "Pelajar Integrasi Satu",
            AppPolicies.RolePelajar);

        using HttpRequestMessage request = new(HttpMethod.Get, "/api/student/aduan?page=1&pageSize=10");
        request.Headers.TryAddWithoutValidation("Accept-Encoding", "br");

        using HttpResponseMessage response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("br", response.Content.Headers.ContentEncoding);
    }

    [Fact]
    public async Task HealthCheck_RateLimit_Returns429WithRetryAfter()
    {
        string ip = fixture.NextClientIp();
        using HttpClient client = fixture.CreateRawClient(ip);

        HttpStatusCode lastStatus = HttpStatusCode.OK;
        for (int i = 0; i < 61; i++)
        {
            using HttpResponseMessage response = await client.GetAsync("/api/health/db");
            lastStatus = response.StatusCode;
            if (lastStatus == HttpStatusCode.TooManyRequests)
            {
                Assert.True(response.Headers.RetryAfter is not null);
                return;
            }
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, lastStatus);
    }
}

