using System.Net;
using System.Net.Http.Headers;
using System.Text;
using ComplaintManagementSystem.Frontend.Models.Admin;
using ComplaintManagementSystem.Frontend.Models.Aduan;
using ComplaintManagementSystem.Frontend.Models.Auth;
using ComplaintManagementSystem.Frontend.Models.Common;
using ComplaintManagementSystem.Frontend.Services;
using Xunit;

namespace ComplaintManagementSystem.UnitTests.Frontend.Services;

public sealed class FrontendApiClientsTests
{
    private static readonly string SampleAduanJson = """
        {
          "id": "01940000-0000-7000-8000-000000000001",
          "idRujukan": "ADN-2026-ABCD1234",
          "pelajarId": "01940000-0000-7000-8000-000000000002",
          "description": "Lampu rosak",
          "status": "Baru",
          "catatanAdmin": null,
          "adaGambar": true,
          "gambarUrl": "/api/student/aduan/ADN-2026-ABCD1234/gambar",
          "createdAtUtc": "2026-12-27T04:00:00Z",
          "updatedAtUtc": null
        }
        """;

    private static readonly string SampleAdminAduanJson = """
        {
          "id": "01940000-0000-7000-8000-000000000001",
          "idRujukan": "ADN-2026-ABCD1234",
          "pelajarId": "01940000-0000-7000-8000-000000000002",
          "pelajarNoMatrik": "S20260001",
          "pelajarNama": "Ali",
          "description": "Lampu rosak",
          "status": "DalamProses",
          "catatanAdmin": "Semak",
          "adaGambar": true,
          "gambarUrl": "/api/admin/aduan/ADN-2026-ABCD1234/gambar",
          "createdAtUtc": "2026-12-27T04:00:00Z",
          "updatedAtUtc": "2026-12-27T04:10:00Z",
          "rowVersion": "AAAAAAAAAAE=",
          "updatedByAdminId": "01940000-0000-7000-8000-000000000099"
        }
        """;

    [Fact]
    public async Task HealthApiClient_SuccessAndNetworkError()
    {
        using HttpClient okClient = CreateClient(_ => JsonResponse(HttpStatusCode.OK, """{"status":"Connected","database":"SqlServer"}"""));
        ApiResult<DatabaseHealthResponseDto> ok = await new HealthApiClient(okClient).CheckDatabaseAsync();
        Assert.True(ok.IsSuccess);
        Assert.Equal("Connected", ok.Value!.Status);

        using HttpClient failClient = new(new ThrowingHandler()) { BaseAddress = new Uri("https://localhost:7007/") };
        ApiResult<DatabaseHealthResponseDto> fail = await new HealthApiClient(failClient).CheckDatabaseAsync();
        Assert.False(fail.IsSuccess);
        Assert.False(string.IsNullOrWhiteSpace(fail.ErrorMessage));
    }

    [Fact]
    public async Task AuthApiClient_CoversRegisterStudentLoginAndAdminLogin()
    {
        List<string> paths = [];
        using HttpClient client = CreateClient(req =>
        {
            paths.Add(req.RequestUri!.AbsolutePath);
            if (req.RequestUri.AbsolutePath.Contains("admin"))
            {
                return JsonResponse(HttpStatusCode.OK, """{"accessToken":"a-tok","expiresAtUtc":"2026-12-27T05:00:00Z","user":{"id":"01940000-0000-7000-8000-000000000099","email":"admin@edu.my","nama":"Admin"}}""");
            }

            return JsonResponse(HttpStatusCode.Created, """{"accessToken":"s-tok","expiresAtUtc":"2026-12-27T05:00:00Z","user":{"id":"01940000-0000-7000-8000-000000000002","noMatrik":"S1","email":"s@edu.my","nama":"Siti"}}""");
        });

        AuthApiClient auth = new(client);
        Assert.True((await auth.RegisterStudentAsync(new RegisterRequestDto("S1", "s@edu.my", "Siti", new DateOnly(2004, 1, 1), "Strong!123"))).IsSuccess);
        Assert.True((await auth.LoginStudentAsync(new LoginRequestDto("S1", "Strong!123"))).IsSuccess);
        Assert.True((await auth.LoginAdminAsync(new AdminLoginRequestDto("admin@edu.my", "Strong!123"))).IsSuccess);

        Assert.Equal(["/api/student/register", "/api/student/login", "/api/admin/login"], paths);
    }

    [Fact]
    public async Task StudentAduanApiClient_CoversAllFiveEndpoints()
    {
        List<(HttpMethod Method, string PathAndQuery, string? Idem)> calls = [];
        using HttpClient client = CreateClient(req =>
        {
            string? idem = req.Headers.TryGetValues("Idempotency-Key", out IEnumerable<string>? v) ? v.SingleOrDefault() : null;
            calls.Add((req.Method, req.RequestUri!.PathAndQuery, idem));

            if (req.Method == HttpMethod.Post)
            {
                return JsonResponse(HttpStatusCode.Created, SampleAduanJson);
            }

            if (req.RequestUri.AbsolutePath.EndsWith("/gambar"))
            {
                HttpResponseMessage imgRes = new(HttpStatusCode.OK) { Content = new ByteArrayContent([0x89, 0x50, 0x4E, 0x47]) };
                imgRes.Content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
                return imgRes;
            }

            if (req.RequestUri.AbsolutePath.Contains("/cursor"))
            {
                return JsonResponse(HttpStatusCode.OK, $$"""{"items":[{{SampleAduanJson}}],"pageSize":15,"nextCursor":"cur1","hasMore":true}""");
            }

            if (req.RequestUri.AbsolutePath.EndsWith("/aduan"))
            {
                return JsonResponse(HttpStatusCode.OK, $$"""{"items":[{{SampleAduanJson}}],"page":1,"pageSize":50,"totalCount":1}""");
            }

            return JsonResponse(HttpStatusCode.OK, SampleAduanJson);
        });

        StudentAduanApiClient api = new(client);
        Assert.True((await api.CreateAsync("Lampu rosak", [1, 2, 3], "a.png", "image/png", "idem-1")).IsSuccess);
        Assert.True((await api.CreateAsync("Tanpa gambar", null, null, null, null)).IsSuccess);
        Assert.True((await api.GetPagedAsync(0, 999, "Baru")).IsSuccess);
        Assert.True((await api.GetCursorAsync("a+b/c=", 15, "Baru")).IsSuccess);
        Assert.True((await api.GetByIdRujukanAsync("ADN 2026/1")).IsSuccess);
        ApiResult<ImageBinaryContent> img = await api.GetGambarAsync("ADN-2026-ABCD1234");

        Assert.True(img.IsSuccess);
        Assert.Equal("image/png", img.Value!.ContentType);
        Assert.Equal("idem-1", calls[0].Idem);
        Assert.Null(calls[1].Idem);
        Assert.Contains("page=1&pageSize=50&status=Baru", calls[2].PathAndQuery);
        Assert.Contains("cursor=a%2Bb%2Fc%3D", calls[3].PathAndQuery);
        Assert.Equal("/api/student/aduan/ADN%202026%2F1", calls[4].PathAndQuery);
    }

    [Fact]
    public async Task AdminApiClient_CoversAllEightEndpoints()
    {
        List<(HttpMethod Method, string PathAndQuery)> calls = [];
        Guid studentId = Guid.NewGuid();
        string samplePelajarJson = $$"""
            {
              "id": "{{studentId}}",
              "noMatrik": "S20260001",
              "email": "s1@edu.my",
              "nama": "Siti",
              "dateOfBirth": "2004-05-14",
              "isActive": false,
              "createdAtUtc": "2026-12-27T04:00:00Z",
              "updatedAtUtc": "2026-12-27T04:10:00Z",
              "rowVersion": "AAAAAAAAAAE="
            }
            """;

        using HttpClient client = CreateClient(req =>
        {
            calls.Add((req.Method, req.RequestUri!.PathAndQuery));
            string path = req.RequestUri.AbsolutePath;

            if (path.EndsWith("/gambar"))
            {
                HttpResponseMessage imgRes = new(HttpStatusCode.OK) { Content = new ByteArrayContent([0xFF, 0xD8, 0xFF]) };
                imgRes.Content.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
                return imgRes;
            }

            if (path.StartsWith("/api/admin/students"))
            {
                if (req.Method == HttpMethod.Patch) return JsonResponse(HttpStatusCode.OK, samplePelajarJson);
                if (path.Contains("/cursor")) return JsonResponse(HttpStatusCode.OK, $$"""{"items":[{{samplePelajarJson}}],"pageSize":15,"nextCursor":null,"hasMore":false}""");
                return JsonResponse(HttpStatusCode.OK, $$"""{"items":[{{samplePelajarJson}}],"page":1,"pageSize":20,"totalCount":1}""");
            }

            if (path.Contains("/cursor")) return JsonResponse(HttpStatusCode.OK, $$"""{"items":[{{SampleAdminAduanJson}}],"pageSize":15,"nextCursor":null,"hasMore":false}""");
            if (path.EndsWith("/aduan")) return JsonResponse(HttpStatusCode.OK, $$"""{"items":[{{SampleAdminAduanJson}}],"page":1,"pageSize":20,"totalCount":1}""");
            return JsonResponse(HttpStatusCode.OK, SampleAdminAduanJson);
        });

        AdminApiClient api = new(client);
        Assert.True((await api.GetAllAduanPagedAsync(1, 20, "DalamProses")).IsSuccess);
        Assert.True((await api.GetAllAduanCursorAsync("cur+1=", 15, "DalamProses")).IsSuccess);
        Assert.True((await api.GetAduanByIdRujukanAsync("ADN-2026-ABCD1234")).IsSuccess);
        Assert.Equal("image/jpeg", (await api.GetAduanGambarAsync("ADN-2026-ABCD1234")).Value!.ContentType);
        Assert.True((await api.UpdateAduanStatusAsync("ADN-2026-ABCD1234", new UpdateAduanStatusRequestDto("Selesai", null, "AAAAAAAAAAE="))).IsSuccess);
        Assert.True((await api.GetStudentsPagedAsync(1, 20)).IsSuccess);
        Assert.True((await api.GetStudentsCursorAsync("scur=", 15)).IsSuccess);
        Assert.True((await api.UpdateStudentStatusAsync(studentId, new UpdatePelajarStatusRequestDto(false, "AAAAAAAAAAA="))).IsSuccess);

        Assert.Equal(8, calls.Count);
        Assert.Equal(HttpMethod.Patch, calls[4].Method);
        Assert.Equal(HttpMethod.Patch, calls[7].Method);
        Assert.Contains("cursor=cur%2B1%3D", calls[1].PathAndQuery);
        Assert.Contains("cursor=scur%3D", calls[6].PathAndQuery);
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode code, string json)
    {
        return new HttpResponseMessage(code)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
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
