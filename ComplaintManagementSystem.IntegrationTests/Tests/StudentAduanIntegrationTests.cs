using System.Net;
using ComplaintManagementSystem.Frontend.Models.Aduan;
using ComplaintManagementSystem.Frontend.Models.Auth;
using ComplaintManagementSystem.Frontend.Models.Common;
using ComplaintManagementSystem.IntegrationTests.Infrastructure;
using Xunit;

namespace ComplaintManagementSystem.IntegrationTests.Tests;

[Collection("BackendSql")]
public sealed class StudentAduanIntegrationTests(BackendTestFixture fixture)
{
    [Fact]
    public async Task CreateGetImageAndIdempotency_FullStudentFlowViaFrontendClient()
    {
        using FrontendClientBundle student1 = fixture.CreateFrontendClientBundle();
        using FrontendClientBundle student2 = fixture.CreateFrontendClientBundle();

        ApiResult<AuthTokenResponseDto<PelajarProfileDto>> login1 =
            await student1.Auth.LoginStudentAsync(new LoginRequestDto(BackendTestFixture.Student1NoMatrik, BackendTestFixture.SeedPassword));
        await student1.AuthState.SignInStudentAsync(login1.Value!);

        ApiResult<AuthTokenResponseDto<PelajarProfileDto>> login2 =
            await student2.Auth.LoginStudentAsync(new LoginRequestDto(BackendTestFixture.Student2NoMatrik, BackendTestFixture.SeedPassword));
        await student2.AuthState.SignInStudentAsync(login2.Value!);

        string idemKey = $"int-{Guid.NewGuid():N}";
        ApiResult<AduanResponseDto> created = await student1.StudentAduan.CreateAsync(
            "\uD83D\uDC68\u200D\uD83D\uDC69\u200D\uD83D\uDC67 Lampu blok C rosak teruk.",
            BackendTestFixture.ValidPngBytes,
            "bukti.png",
            "image/png",
            idemKey);

        Assert.True(created.IsSuccess);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.True(created.Value!.AdaGambar);

        // Replay dengan kunci sama & payload sama -> pulangkan IdRujukan sama
        ApiResult<AduanResponseDto> replay = await student1.StudentAduan.CreateAsync(
            "\uD83D\uDC68\u200D\uD83D\uDC69\u200D\uD83D\uDC67 Lampu blok C rosak teruk.",
            BackendTestFixture.ValidPngBytes,
            "bukti.png",
            "image/png",
            idemKey);
        Assert.True(replay.IsSuccess);
        Assert.Equal(created.Value.IdRujukan, replay.Value!.IdRujukan);

        // Kunci sama tetapi payload berbeza -> 409 Conflict
        ApiResult<AduanResponseDto> conflict = await student1.StudentAduan.CreateAsync(
            "Kandungan berbeza menggunakan kunci sama.",
            null,
            null,
            null,
            idemKey);
        Assert.True(conflict.IsConflict);

        // Ketepatan CreatedAtUtc POST == GET (datetime2(3))
        ApiResult<AduanResponseDto> detail = await student1.StudentAduan.GetByIdRujukanAsync(created.Value.IdRujukan);
        Assert.True(detail.IsSuccess);
        Assert.Equal(created.Value.CreatedAtUtc.Ticks, detail.Value!.CreatedAtUtc.Ticks);

        // Muat turun gambar sah
        ApiResult<ImageBinaryContent> image = await student1.StudentAduan.GetGambarAsync(created.Value.IdRujukan);
        Assert.True(image.IsSuccess);
        Assert.Equal("image/png", image.Value!.ContentType);
        Assert.Equal(BackendTestFixture.ValidPngBytes, image.Value.Bytes);

        // Perlindungan IDOR: pelajar kedua tidak boleh lihat aduan pelajar pertama
        ApiResult<AduanResponseDto> idor = await student2.StudentAduan.GetByIdRujukanAsync(created.Value.IdRujukan);
        Assert.True(idor.IsNotFound);

        // Parameter idRujukan terlalu panjang -> 404
        ApiResult<AduanResponseDto> oversized = await student1.StudentAduan.GetByIdRujukanAsync(new string('A', 64));
        Assert.True(oversized.IsNotFound);

        // Paginasi page=int.MaxValue selamat (tiada SQL overflow)
        ApiResult<PagedResponseDto<AduanResponseDto>> maxPage = await student1.StudentAduan.GetPagedAsync(int.MaxValue, 20);
        Assert.True(maxPage.IsSuccess);
        Assert.Empty(maxPage.Value!.Items);

        // Cursor pagination berfungsi
        ApiResult<CursorPagedResponseDto<AduanResponseDto>> cursorPage = await student1.StudentAduan.GetCursorAsync(null, 10);
        Assert.True(cursorPage.IsSuccess);
        Assert.Contains(cursorPage.Value!.Items, item => item.IdRujukan == created.Value.IdRujukan);
    }

    [Fact]
    public async Task CreateAduan_RejectsCorruptImageAndInvisibleText()
    {
        using FrontendClientBundle student = fixture.CreateFrontendClientBundle();
        ApiResult<AuthTokenResponseDto<PelajarProfileDto>> login =
            await student.Auth.LoginStudentAsync(new LoginRequestDto(BackendTestFixture.Student2NoMatrik, BackendTestFixture.SeedPassword));
        await student.AuthState.SignInStudentAsync(login.Value!);

        ApiResult<AduanResponseDto> badImage = await student.StudentAduan.CreateAsync(
            "Aduan dengan gambar rosak.",
            BackendTestFixture.TruncatedPngBytes,
            "rosak.png",
            "image/png",
            $"badimg-{Guid.NewGuid():N}");
        Assert.Equal(HttpStatusCode.BadRequest, badImage.StatusCode);

        ApiResult<AduanResponseDto> invisibleText = await student.StudentAduan.CreateAsync(
            "\u200D\u200D",
            null,
            null,
            null,
            $"invtxt-{Guid.NewGuid():N}");
        Assert.Equal(HttpStatusCode.BadRequest, invisibleText.StatusCode);
    }

    [Fact]
    public async Task CreateAduan_RateLimit_Returns429WithRetryAfterForSameStudent()
    {
        // Daftar pelajar khas supaya tidak mengganggu kuota aduan-create pelajar benih lain.
        using FrontendClientBundle freshStudent = fixture.CreateFrontendClientBundle();
        string tag = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        ApiResult<AuthTokenResponseDto<PelajarProfileDto>> reg = await freshStudent.Auth.RegisterStudentAsync(
            new RegisterRequestDto($"RL{tag}", $"rl.{tag.ToLowerInvariant()}@cms.edu.my", "Pelajar Rate Limit", new DateOnly(2004, 1, 1), "RateLimit!123"));
        Assert.True(reg.IsSuccess);
        await freshStudent.AuthState.SignInStudentAsync(reg.Value!);

        for (int i = 0; i < 5; i++)
        {
            ApiResult<AduanResponseDto> ok = await freshStudent.StudentAduan.CreateAsync(
                $"Aduan rate limit #{i + 1}.",
                null,
                null,
                null,
                $"rl-{tag}-{i}");
            Assert.True(ok.IsSuccess);
        }

        ApiResult<AduanResponseDto> limited = await freshStudent.StudentAduan.CreateAsync(
            "Aduan ke-6 yang mesti disekat.",
            null,
            null,
            null,
            $"rl-{tag}-6");

        Assert.True(limited.IsRateLimited);
        Assert.True(limited.RetryAfterSeconds is > 0);
    }
}

