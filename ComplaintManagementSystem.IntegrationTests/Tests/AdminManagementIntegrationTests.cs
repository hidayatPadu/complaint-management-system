using System.Net;
using ComplaintManagementSystem.Frontend.Models.Admin;
using ComplaintManagementSystem.Frontend.Models.Aduan;
using ComplaintManagementSystem.Frontend.Models.Auth;
using ComplaintManagementSystem.Frontend.Models.Common;
using ComplaintManagementSystem.IntegrationTests.Infrastructure;
using Xunit;

namespace ComplaintManagementSystem.IntegrationTests.Tests;

[Collection("BackendSql")]
public sealed class AdminManagementIntegrationTests(BackendTestFixture fixture)
{
    [Fact]
    public async Task AdminStatusWorkflow_EnforcesStateMachineRowVersionAndAuditTrail()
    {
        // Daftar pelajar khas supaya tidak menggunakan kuota aduan-create pelajar benih lain.
        using FrontendClientBundle student = fixture.CreateFrontendClientBundle();
        string tag = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        ApiResult<AuthTokenResponseDto<PelajarProfileDto>> reg = await student.Auth.RegisterStudentAsync(
            new RegisterRequestDto($"ADM{tag}", $"adm.{tag.ToLowerInvariant()}@cms.edu.my", "Pelajar Workflow", new DateOnly(2004, 4, 20), "Workflow!123"));
        await student.AuthState.SignInStudentAsync(reg.Value!);

        ApiResult<AduanResponseDto> created = await student.StudentAduan.CreateAsync(
            "Paip bocor di tingkat dua.",
            BackendTestFixture.ValidPngBytes,
            "paip.png",
            "image/png",
            $"wf-{tag}");
        Assert.True(created.IsSuccess);
        string idRujukan = created.Value!.IdRujukan;

        using FrontendClientBundle admin = fixture.CreateFrontendClientBundle();
        ApiResult<AuthTokenResponseDto<AdminProfileDto>> adminLogin =
            await admin.Auth.LoginAdminAsync(new AdminLoginRequestDto(BackendTestFixture.AdminEmail, BackendTestFixture.SeedPassword));
        Assert.True(adminLogin.IsSuccess);
        await admin.AuthState.SignInAdminAsync(adminLogin.Value!);

        // Admin boleh baca butiran dan gambar
        ApiResult<AdminAduanResponseDto> fetched = await admin.Admin.GetAduanByIdRujukanAsync(idRujukan);
        Assert.True(fetched.IsSuccess);
        ApiResult<ImageBinaryContent> adminImage = await admin.Admin.GetAduanGambarAsync(idRujukan);
        Assert.True(adminImage.IsSuccess);
        Assert.Equal("image/png", adminImage.Value!.ContentType);

        // Lompatan tidak sah: Baru -> Selesai ditolak 400
        ApiResult<AdminAduanResponseDto> invalidJump = await admin.Admin.UpdateAduanStatusAsync(
            idRujukan,
            new UpdateAduanStatusRequestDto("Selesai", "Lompat terus", fetched.Value!.RowVersion));
        Assert.Equal(HttpStatusCode.BadRequest, invalidJump.StatusCode);

        // Tolak tanpa catatan (atau catatan halimunan) -> 400
        ApiResult<AdminAduanResponseDto> rejectBlank = await admin.Admin.UpdateAduanStatusAsync(
            idRujukan,
            new UpdateAduanStatusRequestDto("Ditolak", "\u200D\u200D", fetched.Value.RowVersion));
        Assert.Equal(HttpStatusCode.BadRequest, rejectBlank.StatusCode);

        // Baru -> DalamProses dengan catatan awal
        ApiResult<AdminAduanResponseDto> inProgress = await admin.Admin.UpdateAduanStatusAsync(
            idRujukan,
            new UpdateAduanStatusRequestDto("DalamProses", "Juruteknik sedang menyemak.", fetched.Value.RowVersion));
        Assert.True(inProgress.IsSuccess);
        Assert.Equal("DalamProses", inProgress.Value!.Status);
        Assert.Equal(fixture.AdminId, inProgress.Value.UpdatedByAdminId);

        // RowVersion lama -> 409 Conflict
        ApiResult<AdminAduanResponseDto> stale = await admin.Admin.UpdateAduanStatusAsync(
            idRujukan,
            new UpdateAduanStatusRequestDto("Selesai", "Guna RV lama", fetched.Value.RowVersion));
        Assert.True(stale.IsConflict);

        // BiDi override pada catatan pilihan -> 400
        ApiResult<AdminAduanResponseDto> bidi = await admin.Admin.UpdateAduanStatusAsync(
            idRujukan,
            new UpdateAduanStatusRequestDto("Selesai", "\u202E", inProgress.Value.RowVersion));
        Assert.Equal(HttpStatusCode.BadRequest, bidi.StatusCode);

        // DalamProses -> Selesai tanpa catatan baharu mengekalkan catatan sedia ada
        ApiResult<AdminAduanResponseDto> completed = await admin.Admin.UpdateAduanStatusAsync(
            idRujukan,
            new UpdateAduanStatusRequestDto("Selesai", null, inProgress.Value.RowVersion));
        Assert.True(completed.IsSuccess);
        Assert.Equal("Selesai", completed.Value!.Status);
        Assert.Equal("Juruteknik sedang menyemak.", completed.Value.CatatanAdmin);

        // Status akhir Selesai tidak boleh ditukar semula
        ApiResult<AdminAduanResponseDto> afterTerminal = await admin.Admin.UpdateAduanStatusAsync(
            idRujukan,
            new UpdateAduanStatusRequestDto("Ditolak", "Cuba buka semula", completed.Value.RowVersion));
        Assert.Equal(HttpStatusCode.BadRequest, afterTerminal.StatusCode);
    }

    [Fact]
    public async Task DeactivateAndReactivateStudent_InvalidatesActiveCacheImmediately()
    {
        using FrontendClientBundle victim = fixture.CreateFrontendClientBundle();
        string tag = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        ApiResult<AuthTokenResponseDto<PelajarProfileDto>> reg = await victim.Auth.RegisterStudentAsync(
            new RegisterRequestDto($"DEAC{tag}", $"deac.{tag.ToLowerInvariant()}@cms.edu.my", "Pelajar Nyahaktif", new DateOnly(2004, 6, 15), "Deact!123"));
        Assert.True(reg.IsSuccess);
        Guid victimId = reg.Value!.User.Id;
        await victim.AuthState.SignInStudentAsync(reg.Value);

        // Panaskan cache status aktif pelajar
        ApiResult<PagedResponseDto<AduanResponseDto>> warm = await victim.StudentAduan.GetPagedAsync();
        Assert.True(warm.IsSuccess);

        using FrontendClientBundle admin = fixture.CreateFrontendClientBundle();
        ApiResult<AuthTokenResponseDto<AdminProfileDto>> adminLogin =
            await admin.Auth.LoginAdminAsync(new AdminLoginRequestDto(BackendTestFixture.AdminEmail, BackendTestFixture.SeedPassword));
        await admin.AuthState.SignInAdminAsync(adminLogin.Value!);

        // Cari pelajar melalui cursor list admin
        ApiResult<CursorPagedResponseDto<AdminPelajarResponseDto>> list = await admin.Admin.GetStudentsCursorAsync(null, 50);
        Assert.True(list.IsSuccess);
        AdminPelajarResponseDto target = Assert.Single(list.Value!.Items, item => item.Id == victimId);

        // No-op (kekal true) tidak mengubah RowVersion
        ApiResult<AdminPelajarResponseDto> noOp = await admin.Admin.UpdateStudentStatusAsync(
            victimId,
            new UpdatePelajarStatusRequestDto(true, target.RowVersion));
        Assert.True(noOp.IsSuccess);
        Assert.Equal(target.RowVersion, noOp.Value!.RowVersion);

        // Nyahaktifkan pelajar -> cache terbatal serta-merta
        ApiResult<AdminPelajarResponseDto> deactivated = await admin.Admin.UpdateStudentStatusAsync(
            victimId,
            new UpdatePelajarStatusRequestDto(false, target.RowVersion));
        Assert.True(deactivated.IsSuccess);
        Assert.False(deactivated.Value!.IsActive);

        ApiResult<PagedResponseDto<AduanResponseDto>> blocked = await victim.StudentAduan.GetPagedAsync();
        Assert.True(blocked.IsUnauthorized);
        Assert.False(victim.AuthState.IsAuthenticated);

        // Aktifkan semula supaya log masuk berjaya kembali
        ApiResult<AdminPelajarResponseDto> reactivated = await admin.Admin.UpdateStudentStatusAsync(
            victimId,
            new UpdatePelajarStatusRequestDto(true, deactivated.Value.RowVersion));
        Assert.True(reactivated.IsSuccess);
        Assert.True(reactivated.Value!.IsActive);
    }
}

