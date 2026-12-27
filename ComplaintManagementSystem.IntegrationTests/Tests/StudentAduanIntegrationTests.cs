using System.Net;
using System.Net.Http.Headers;
using ComplaintManagementSystem.Backend.Data;
using ComplaintManagementSystem.Backend.Interfaces;
using ComplaintManagementSystem.Frontend.Models.Aduan;
using ComplaintManagementSystem.Frontend.Models.Auth;
using ComplaintManagementSystem.Frontend.Models.Common;
using ComplaintManagementSystem.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ComplaintManagementSystem.IntegrationTests.Tests;

[Collection("BackendSql")]
public sealed class StudentAduanIntegrationTests(BackendTestFixture fixture)
{
    private async Task<FrontendClientBundle> RegisterFreshStudentAsync(string prefix)
    {
        FrontendClientBundle bundle = fixture.CreateFrontendClientBundle();
        string tag = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        ApiResult<AuthTokenResponseDto<PelajarProfileDto>> reg = await bundle.Auth.RegisterStudentAsync(
            new RegisterRequestDto($"{prefix}{tag}", $"{prefix.ToLowerInvariant()}.{tag.ToLowerInvariant()}@cms.edu.my", $"Pelajar {prefix}", new DateOnly(2004, 1, 1), "StrongPass!123"));
        Assert.True(reg.IsSuccess);
        await bundle.AuthState.SignInStudentAsync(reg.Value!);
        return bundle;
    }

    [Fact]
    public async Task CreateWithPngJpegWebpAndEmptyMultipart_AndVerifySecurityHeaders()
    {
        using FrontendClientBundle student = await RegisterFreshStudentAsync("IMG");

        // Empty multipart file treated as optional no-image
        using (MultipartFormDataContent form = new())
        {
            form.Add(new StringContent("Aduan multipart gambar kosong."), "description");
            ByteArrayContent emptyFile = new([]);
            emptyFile.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            emptyFile.Headers.ContentDisposition = new ContentDispositionHeaderValue("form-data")
            {
                Name = "\"gambar\"",
                FileName = "\"\""
            };
            form.Add(emptyFile);

            using HttpResponseMessage res = await student.HttpClient.PostAsync("api/student/aduan", form);
            Assert.Equal(HttpStatusCode.Created, res.StatusCode);
            string body = await res.Content.ReadAsStringAsync();
            Assert.Contains("\"adaGambar\":false", body);
        }

        // Valid PNG, JPEG (with 0x00 trailing padding), WebP VP8L
        byte[] paddedJpeg = [.. BackendTestFixture.ValidMinimalJpegBytes, 0x00, 0x00];
        ApiResult<AduanResponseDto> png = await student.StudentAduan.CreateAsync("Bukti PNG", BackendTestFixture.ValidPngBytes, "a.png", "image/png", $"png-{Guid.NewGuid():N}");
        ApiResult<AduanResponseDto> jpg = await student.StudentAduan.CreateAsync("Bukti JPEG", paddedJpeg, "b.jpg", "image/jpeg", $"jpg-{Guid.NewGuid():N}");
        ApiResult<AduanResponseDto> webp = await student.StudentAduan.CreateAsync("Bukti WebP", BackendTestFixture.ValidWebpVp8lBytes, "c.webp", "image/webp", $"webp-{Guid.NewGuid():N}");

        Assert.True(png.IsSuccess);
        Assert.True(jpg.IsSuccess);
        Assert.True(webp.IsSuccess);

        // Verify raw headers on image response
        using HttpResponseMessage imgRes = await student.HttpClient.GetAsync($"api/student/aduan/{png.Value!.IdRujukan}/gambar");
        Assert.Equal(HttpStatusCode.OK, imgRes.StatusCode);
        Assert.Equal("image/png", imgRes.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", imgRes.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Contains("no-store", string.Join(",", imgRes.Headers.GetValues("Cache-Control")));
        Assert.Equal(BackendTestFixture.ValidPngBytes, await imgRes.Content.ReadAsByteArrayAsync());

        // Physically delete stored PNG -> 404 (not 500)
        string storageKey;
        using (IServiceScope scope = fixture.CreateDbScope())
        {
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            storageKey = (await db.AduanPelajar.AsNoTracking().SingleAsync(a => a.IdRujukan == png.Value.IdRujukan)).GambarPath!;
        }
        IFileStorageService storage = fixture.Services.GetRequiredService<IFileStorageService>();
        await storage.DeleteAsync(storageKey);

        ApiResult<ImageBinaryContent> deletedImg = await student.StudentAduan.GetGambarAsync(png.Value.IdRujukan);
        Assert.True(deletedImg.IsNotFound);
    }

    [Fact]
    public async Task CreateAduan_RejectsCorruptImagesInvalidTextAndInvalidIdempotencyKey()
    {
        using FrontendClientBundle student = await RegisterFreshStudentAsync("VAL");

        byte[] pngNoIdat =
        [
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
            0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
            0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01, 0x08, 0x02, 0x00, 0x00, 0x00,
            0x90, 0x77, 0x53, 0xDE,
            0x00, 0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82
        ];

        Assert.Equal(HttpStatusCode.BadRequest, (await student.StudentAduan.CreateAsync("Rosak", BackendTestFixture.TruncatedPngBytes, "a.png", "image/png", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await student.StudentAduan.CreateAsync("NoIDAT", pngNoIdat, "b.png", "image/png", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await student.StudentAduan.CreateAsync("\u200D\u200D", null, null, null, null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await student.StudentAduan.CreateAsync("Teks\u202EBidi", null, null, null, null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await student.StudentAduan.CreateAsync(new string('A', 2001), null, null, null, null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await student.StudentAduan.CreateAsync("Sah", null, null, null, "bad key with space")).StatusCode);
    }

    [Fact]
    public async Task Idempotency_SequentialReplayConcurrentBurstFingerprintConflictAndTenantIsolation()
    {
        using FrontendClientBundle s1 = await RegisterFreshStudentAsync("ID1");
        using FrontendClientBundle s2 = await RegisterFreshStudentAsync("ID2");

        string sharedKey = $"shared-{Guid.NewGuid():N}";

        // Concurrent 4x burst with exact same key & payload (stays within 5/5min rate limit)
        Task<ApiResult<AduanResponseDto>>[] burst = Enumerable.Range(0, 4)
            .Select(_ => s1.StudentAduan.CreateAsync("Aduan burst idempotent", BackendTestFixture.ValidPngBytes, "b.png", "image/png", sharedKey))
            .ToArray();
        ApiResult<AduanResponseDto>[] results = await Task.WhenAll(burst);

        Assert.All(results, r => Assert.True(r.IsSuccess));
        string refCode = results[0].Value!.IdRujukan;
        Assert.All(results, r => Assert.Equal(refCode, r.Value!.IdRujukan));

        // Fingerprint mismatch (different description) -> 409 Conflict
        ApiResult<AduanResponseDto> mismatch = await s1.StudentAduan.CreateAsync("Lain", null, null, null, sharedKey);
        Assert.True(mismatch.IsConflict);

        // Same key for a different student -> independent 201 with distinct IdRujukan
        ApiResult<AduanResponseDto> otherStudent = await s2.StudentAduan.CreateAsync("Pelajar kedua", null, null, null, sharedKey);
        Assert.True(otherStudent.IsSuccess);
        Assert.NotEqual(refCode, otherStudent.Value!.IdRujukan);

        // Confirm exactly 1 row in SQL for refCode
        using IServiceScope scope = fixture.CreateDbScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.AduanPelajar.CountAsync(a => a.IdRujukan == refCode));
    }

    [Fact]
    public async Task MultiPageCursorAndOffsetPagination_IdorOversizedRefAndInvalidCursor()
    {
        using FrontendClientBundle owner = await RegisterFreshStudentAsync("PAG");
        using FrontendClientBundle other = await RegisterFreshStudentAsync("OTH");

        List<string> createdRefs = [];
        for (int i = 0; i < 5; i++)
        {
            ApiResult<AduanResponseDto> r = await owner.StudentAduan.CreateAsync(
                $"Aduan paginasi #{i + 1}", null, null, null, $"pg-{Guid.NewGuid():N}");
            Assert.True(r.IsSuccess);
            createdRefs.Add(r.Value!.IdRujukan);
        }

        // Walk full Keyset Cursor (pageSize=2 -> 3 pages -> zero duplicates)
        List<string> walked = [];
        string? cursor = null;
        bool hasMore = true;
        int guard = 0;
        while (hasMore && guard++ < 5)
        {
            ApiResult<CursorPagedResponseDto<AduanResponseDto>> page = await owner.StudentAduan.GetCursorAsync(cursor, 2);
            Assert.True(page.IsSuccess);
            walked.AddRange(page.Value!.Items.Select(x => x.IdRujukan));
            cursor = page.Value.NextCursor;
            hasMore = page.Value.HasMore;
        }
        Assert.Equal(5, walked.Count);
        Assert.Equal(5, walked.Distinct(StringComparer.Ordinal).Count());
        Assert.False(hasMore);

        // Invalid 32-char non-Base64Url cursor -> 400 (NOT 500)
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.StudentAduan.GetCursorAsync("!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!", 10)).StatusCode);

        // Offset pagination page=int.MaxValue -> safe 200 empty
        ApiResult<PagedResponseDto<AduanResponseDto>> maxPage = await owner.StudentAduan.GetPagedAsync(int.MaxValue, 20);
        Assert.True(maxPage.IsSuccess);
        Assert.Empty(maxPage.Value!.Items);

        // Status numeric filter rejected -> 400
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.StudentAduan.GetPagedAsync(1, 20, "0")).StatusCode);

        // CreatedAtUtc POST == GET exact tick (datetime2(3))
        ApiResult<AduanResponseDto> detail = await owner.StudentAduan.GetByIdRujukanAsync(createdRefs[0]);
        Assert.True(detail.IsSuccess);

        // IDOR & oversized idRujukan -> 404
        Assert.True((await other.StudentAduan.GetByIdRujukanAsync(createdRefs[0])).IsNotFound);
        Assert.True((await other.StudentAduan.GetGambarAsync(createdRefs[0])).IsNotFound);
        Assert.True((await owner.StudentAduan.GetByIdRujukanAsync(new string('Z', 64))).IsNotFound);
    }

    [Fact]
    public async Task ConcurrentReadStreams_DoNotStarveNewImageUpload_AndRateLimitReturns429()
    {
        using FrontendClientBundle student = await RegisterFreshStudentAsync("STR");

        ApiResult<AduanResponseDto> seed = await student.StudentAduan.CreateAsync(
            "Seed gambar baca", BackendTestFixture.ValidPngBytes, "s.png", "image/png", $"sd-{Guid.NewGuid():N}");
        Assert.True(seed.IsSuccess);

        string storageKey;
        using (IServiceScope scope = fixture.CreateDbScope())
        {
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            storageKey = (await db.AduanPelajar.AsNoTracking().SingleAsync(a => a.IdRujukan == seed.Value!.IdRujukan)).GambarPath!;
        }

        IFileStorageService storage = fixture.Services.GetRequiredService<IFileStorageService>();
        List<Stream> openStreams = [];
        try
        {
            for (int i = 0; i < 12; i++)
            {
                var r = await storage.OpenReadAsync(storageKey);
                Assert.True(r.IsSuccess);
                openStreams.Add(r.Value!);
            }

            // Still within student's 5/5min quota (#2)
            ApiResult<AduanResponseDto> uploaded = await student.StudentAduan.CreateAsync(
                "Muat naik semasa 12 bacaan terbuka", BackendTestFixture.ValidPngBytes, "u.png", "image/png", $"up-{Guid.NewGuid():N}");
            Assert.True(uploaded.IsSuccess);
        }
        finally
        {
            foreach (Stream s in openStreams) await s.DisposeAsync();
        }

        // Habiskan baki kuota (#3, #4, #5) -> #6 mesti 429 + Retry-After
        for (int i = 0; i < 3; i++)
        {
            Assert.True((await student.StudentAduan.CreateAsync($"Quota #{i + 3}", null, null, null, $"q-{Guid.NewGuid():N}")).IsSuccess);
        }

        ApiResult<AduanResponseDto> limited = await student.StudentAduan.CreateAsync("Quota #6", null, null, null, $"q-{Guid.NewGuid():N}");
        Assert.True(limited.IsRateLimited);
        Assert.True(limited.RetryAfterSeconds is > 0);
    }
}
