using System.Net;
using System.Text;
using ComplaintManagementSystem.Backend.Configuration;
using ComplaintManagementSystem.Backend.Endpoints;
using ComplaintManagementSystem.Backend.Extensions;
using ComplaintManagementSystem.Frontend.Models.Common;
using ComplaintManagementSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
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
    public async Task HealthCheck_ProductionEnvironment_MasksDatabaseName()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Production
        });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = fixture.TempConnectionString,
            ["Jwt:SecretKey"] = BackendTestFixture.JwtSecret,
            ["Jwt:Issuer"] = "ComplaintManagementSystem",
            ["Jwt:Audience"] = "ComplaintManagementSystemUsers",
            ["FileStorage:RootPath"] = fixture.StorageDir,
            ["ReverseProxy:Enabled"] = "false"
        });
        builder.Services.AddApplicationServices(builder.Configuration);

        WebApplication prodApp = builder.Build();
        prodApp.UseAuthentication();
        prodApp.UseRateLimiter();
        prodApp.UseAuthorization();
        prodApp.MapHealthEndpoints();
        await prodApp.StartAsync();

        try
        {
            using HttpClient client = prodApp.GetTestClient();
            using HttpResponseMessage res = await client.GetAsync("/api/health/db");
            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
            string body = await res.Content.ReadAsStringAsync();
            Assert.Contains("\"SqlServer\"", body);
            Assert.DoesNotContain("ComplaintManagementDb_IntTest_", body);
        }
        finally
        {
            await prodApp.StopAsync();
            await prodApp.DisposeAsync();
        }
    }

    [Fact]
    public async Task CorsPreflight_AllowsConfiguredOrigin_RejectsDisallowed_AndIncludesHeaderOn401()
    {
        using HttpClient client = fixture.CreateRawClient(fixture.NextClientIp());

        using (HttpRequestMessage preflight = new(HttpMethod.Options, "/api/student/aduan"))
        {
            preflight.Headers.Add("Origin", BackendTestFixture.AllowedOrigin);
            preflight.Headers.Add("Access-Control-Request-Method", "POST");
            preflight.Headers.Add("Access-Control-Request-Headers", "Authorization,Idempotency-Key");
            using HttpResponseMessage res = await client.SendAsync(preflight);

            Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
            Assert.Equal(BackendTestFixture.AllowedOrigin, res.Headers.GetValues("Access-Control-Allow-Origin").Single());
            Assert.True(res.Headers.Contains("Access-Control-Max-Age"));
        }

        using (HttpRequestMessage badPreflight = new(HttpMethod.Options, "/api/student/aduan"))
        {
            badPreflight.Headers.Add("Origin", BackendTestFixture.DisallowedOrigin);
            badPreflight.Headers.Add("Access-Control-Request-Method", "GET");
            using HttpResponseMessage res = await client.SendAsync(badPreflight);
            Assert.False(res.Headers.Contains("Access-Control-Allow-Origin"));
        }

        // 401 respons tetap mengandungi header CORS dan expose Retry-After
        using (HttpRequestMessage unauthReq = new(HttpMethod.Get, "/api/student/aduan"))
        {
            unauthReq.Headers.Add("Origin", BackendTestFixture.AllowedOrigin);
            using HttpResponseMessage res = await client.SendAsync(unauthReq);
            Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
            Assert.Equal(BackendTestFixture.AllowedOrigin, res.Headers.GetValues("Access-Control-Allow-Origin").Single());
            Assert.Contains("Retry-After", string.Join(",", res.Headers.GetValues("Access-Control-Expose-Headers")));
        }
    }

    [Theory]
    [InlineData("/api/student/login")]
    [InlineData("/api/student/login/")]
    [InlineData("/api/student/register")]
    [InlineData("/api/admin/login")]
    [InlineData("/api/admin/login/")]
    public async Task BreachGuard_ExcludesCompressionOnAllAuthEndpoints(string path)
    {
        using HttpClient client = fixture.CreateRawClient(fixture.NextClientIp());
        string payload = path.Contains("admin")
            ? $$"""{"email":"{{BackendTestFixture.Admin1Email}}","password":"{{BackendTestFixture.SeedPassword}}"}"""
            : path.Contains("register")
                ? $$"""{"noMatrik":"BR{{Guid.NewGuid():N}}"[..10]}"""
                : $$"""{"identifier":"{{BackendTestFixture.Student1NoMatrik}}","password":"{{BackendTestFixture.SeedPassword}}"}""";

        if (path.Contains("register"))
        {
            string tag = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
            payload = $$"""{"noMatrik":"BR{{tag}}","email":"br.{{tag.ToLowerInvariant()}}@cms.edu.my","nama":"Breach Tester","dateOfBirth":"2004-01-01","password":"{{BackendTestFixture.SeedPassword}}"}""";
        }

        using HttpRequestMessage request = new(HttpMethod.Post, path)
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json")
        };
        request.Headers.TryAddWithoutValidation("Accept-Encoding", "br, gzip");

        using HttpResponseMessage response = await client.SendAsync(request);

        Assert.True(response.IsSuccessStatusCode, $"Expected 2xx for {path}, got {(int)response.StatusCode}");
        Assert.Empty(response.Content.Headers.ContentEncoding);
    }

    [Theory]
    [InlineData("br")]
    [InlineData("gzip")]
    public async Task ResponseCompression_CompressesAduanListJson(string encoding)
    {
        using HttpClient client = fixture.CreateAuthorizedRawClient(
            fixture.Student1Id,
            "Pelajar Integrasi Satu",
            AppPolicies.RolePelajar);

        using HttpRequestMessage request = new(HttpMethod.Get, "/api/student/aduan/cursor?pageSize=10");
        request.Headers.TryAddWithoutValidation("Accept-Encoding", encoding);

        using HttpResponseMessage response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(encoding, response.Content.Headers.ContentEncoding);
    }

    [Fact]
    public async Task JsonSecurity_RejectsDuplicatePropertyKeys_AndOversizedAuthPayload()
    {
        using HttpClient client = fixture.CreateRawClient(fixture.NextClientIp());

        using (HttpRequestMessage dupReq = new(HttpMethod.Post, "/api/student/login")
        {
            Content = new StringContent(
                """{"identifier":"a","identifier":"b","password":"x"}""",
                Encoding.UTF8,
                "application/json")
        })
        {
            using HttpResponseMessage res = await client.SendAsync(dupReq);
            Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        }

        string oversized = $$"""{"identifier":"{{new string('a', 20_000)}}","password":"x"}""";
        using (HttpRequestMessage bigReq = new(HttpMethod.Post, "/api/student/login")
        {
            Content = new StringContent(oversized, Encoding.UTF8, "application/json")
        })
        {
            using HttpResponseMessage res = await client.SendAsync(bigReq);
            Assert.Equal(HttpStatusCode.RequestEntityTooLarge, res.StatusCode);
        }
    }

    [Fact]
    public async Task ReverseProxy_HonorsForwardedForOnlyWhenEnabledAndTrusted()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Development
        });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = fixture.TempConnectionString,
            ["Jwt:SecretKey"] = BackendTestFixture.JwtSecret,
            ["Jwt:Issuer"] = "ComplaintManagementSystem",
            ["Jwt:Audience"] = "ComplaintManagementSystemUsers",
            ["FileStorage:RootPath"] = fixture.StorageDir,
            ["ReverseProxy:Enabled"] = "true",
            ["ReverseProxy:ForwardLimit"] = "1",
            ["ReverseProxy:KnownProxies:0"] = "127.0.0.1"
        });
        builder.Services.AddApplicationServices(builder.Configuration);

        WebApplication proxyApp = builder.Build();
        proxyApp.UseForwardedHeaders();
        proxyApp.MapGet("/__ip", (HttpContext ctx) => ctx.Connection.RemoteIpAddress?.ToString() ?? "none");
        await proxyApp.StartAsync();

        try
        {
            using HttpClient client = proxyApp.GetTestClient();
            using HttpRequestMessage req = new(HttpMethod.Get, "/__ip");
            req.Headers.TryAddWithoutValidation("X-Forwarded-For", "203.0.113.55");
            // TestServer default RemoteIpAddress is null; ensure trusted proxy simulation middleware is explicit.
            using HttpResponseMessage res = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
            string ip = await res.Content.ReadAsStringAsync();
            // Tanpa RemoteIpAddress daripada 127.0.0.1, header TIDAK boleh dipercayai secara terbuka.
            Assert.NotEqual("203.0.113.55", ip);
        }
        finally
        {
            await proxyApp.StopAsync();
            await proxyApp.DisposeAsync();
        }
    }

    [Fact]
    public async Task HealthCheck_RateLimit_Returns429WithRetryAfterAndCamelCaseJson()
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
                Assert.NotNull(response.Headers.RetryAfter);
                string body = await response.Content.ReadAsStringAsync();
                Assert.Contains("\"retryAfterSeconds\":", body);
                return;
            }
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, lastStatus);
    }
}
