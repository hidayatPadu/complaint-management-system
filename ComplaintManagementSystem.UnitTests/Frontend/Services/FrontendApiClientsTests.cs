using System.Net;
using System.Text;
using ComplaintManagementSystem.Frontend.Models.Admin;
using ComplaintManagementSystem.Frontend.Models.Aduan;
using ComplaintManagementSystem.Frontend.Models.Common;
using ComplaintManagementSystem.Frontend.Services;
using Xunit;

namespace ComplaintManagementSystem.UnitTests.Frontend.Services;

public sealed class FrontendApiClientsTests
{
    [Fact]
    public async Task StudentAduanApiClient_CreateAsync_SendsIdempotencyKeyAndMultipart()
    {
        HttpRequestMessage? captured = null;
        string? capturedIdempotency = null;

        using HttpClient client = CreateClient(req =>
        {
            captured = req;
            if (req.Headers.TryGetValues("Idempotency-Key", out IEnumerable<string>? values))
            {
                capturedIdempotency = values.SingleOrDefault();
            }

            string json = """
                {
                  "id": "01940000-0000-7000-8000-000000000001",
                  "idRujukan": "ADN-2026-ABCD1234",
                  "pelajarId": "01940000-0000-7000-8000-000000000002",
                  "description": "Lampu rosak",
                  "status": "Baru",
                  "catatanAdmin": null,
                  "adaGambar": true,
                  "gambarUrl": "/api/student/aduan/ADN-2026-ABCD1234/gambar",
                  "createdAtUtc": "2026-12-25T04:00:00Z",
                  "updatedAtUtc": null
                }
                """;
            return new HttpResponseMessage(HttpStatusCode.Created)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
        });

        StudentAduanApiClient api = new(client);
        ApiResult<AduanResponseDto> result = await api.CreateAsync(
            "Lampu rosak",
            [0x89, 0x50, 0x4E, 0x47],
            "bukti.png",
            "image/png",
            "idem-key-123");

        Assert.True(result.IsSuccess);
        Assert.Equal(HttpStatusCode.Created, result.StatusCode);
        Assert.Equal("ADN-2026-ABCD1234", result.Value!.IdRujukan);
        Assert.Equal("idem-key-123", capturedIdempotency);
        Assert.Equal("api/student/aduan", captured!.RequestUri!.AbsolutePath.TrimStart('/'));
        Assert.IsType<MultipartFormDataContent>(captured.Content);
    }

    [Fact]
    public async Task AdminApiClient_GetAllAduanCursorAsync_EscapesCursorAndStatus()
    {
        Uri? requestedUri = null;
        using HttpClient client = CreateClient(req =>
        {
            requestedUri = req.RequestUri;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"items":[],"pageSize":15,"nextCursor":null,"hasMore":false}""",
                    Encoding.UTF8,
                    "application/json")
            };
        });

        AdminApiClient api = new(client);
        ApiResult<CursorPagedResponseDto<AdminAduanResponseDto>> result =
            await api.GetAllAduanCursorAsync("abc+def/123=", 15, "DalamProses");

        Assert.True(result.IsSuccess);
        Assert.NotNull(requestedUri);
        Assert.Contains("cursor=abc%2Bdef%2F123%3D", requestedUri!.Query);
        Assert.Contains("status=DalamProses", requestedUri.Query);
    }

    [Fact]
    public async Task AdminApiClient_UpdateStudentStatusAsync_UsesPatchMethod()
    {
        HttpMethod? method = null;
        Guid studentId = Guid.NewGuid();
        using HttpClient client = CreateClient(req =>
        {
            method = req.Method;
            string json = $$"""
                {
                  "id": "{{studentId}}",
                  "noMatrik": "S20260001",
                  "email": "s1@edu.my",
                  "nama": "Siti",
                  "dateOfBirth": "2004-05-14",
                  "isActive": false,
                  "createdAtUtc": "2026-12-25T04:00:00Z",
                  "updatedAtUtc": "2026-12-25T04:10:00Z",
                  "rowVersion": "AAAAAAAAAAE="
                }
                """;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
        });

        AdminApiClient api = new(client);
        ApiResult<AdminPelajarResponseDto> result = await api.UpdateStudentStatusAsync(
            studentId,
            new UpdatePelajarStatusRequestDto(false, "AAAAAAAAAAA="));

        Assert.Equal(HttpMethod.Patch, method);
        Assert.True(result.IsSuccess);
        Assert.False(result.Value!.IsActive);
    }

    [Fact]
    public async Task HealthApiClient_NetworkException_ReturnsNetworkErrorResult()
    {
        using HttpClient client = new(new ThrowingHandler()) { BaseAddress = new Uri("https://localhost:7007/") };
        HealthApiClient api = new(client);

        ApiResult<DatabaseHealthResponseDto> result = await api.CheckDatabaseAsync();

        Assert.False(result.IsSuccess);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    private static HttpClient CreateClient(Func<HttpRequestMessage, HttpResponseMessage> responder)
    {
        return new HttpClient(new StubHandler(responder))
        {
            BaseAddress = new Uri("https://localhost:7007/")
        };
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => Task.FromResult(responder(request));
    }

    private sealed class ThrowingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => throw new HttpRequestException("Connection refused");
    }
}

