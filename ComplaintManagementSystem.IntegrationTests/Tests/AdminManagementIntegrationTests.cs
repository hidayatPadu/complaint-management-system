using System.Net;
using System.Text;
using ComplaintManagementSystem.Backend.Data;
using ComplaintManagementSystem.Backend.Data.Entities;
using ComplaintManagementSystem.Frontend.Models.Admin;
using ComplaintManagementSystem.Frontend.Models.Aduan;
using ComplaintManagementSystem.Frontend.Models.Auth;
using ComplaintManagementSystem.Frontend.Models.Common;
using ComplaintManagementSystem.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ComplaintManagementSystem.IntegrationTests.Tests;

[Collection("BackendSql")]
public sealed class AdminManagementIntegrationTests(BackendTestFixture fixture)
{
    private async Task<FrontendClientBundle> LoginAdminAsync(string email)
    {
        FrontendClientBundle bundle = fixture.CreateFrontendClientBundle();
        ApiResult<AuthTokenResponseDto<AdminProfileDto>> login =
            await bundle.Auth.LoginAdminAsync(new AdminLoginRequestDto(email, BackendTestFixture.SeedPassword));
        Assert.True(login.IsSuccess);
        await bundle.AuthState.SignInAdminAsync(login.Value!);
        return bundle;
    }

    private async Task<FrontendClientBundle> RegisterStudentAsync(string prefix)
    {
        FrontendClientBundle bundle = fixture.CreateFrontendClientBundle();
        string tag = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        ApiResult<AuthTokenResponseDto<PelajarProfileDto>> reg = await bundle.Auth.RegisterStudentAsync(
            new RegisterRequestDto($"{prefix}{tag}", $"{prefix.ToLowerInvariant()}.{tag.ToLowerInvariant()}@cms.edu.my", $"Pelajar {prefix}", new DateOnly(2004, 4, 20), "Workflow!123"));
        Assert.True(reg.IsSuccess);
        await bundle.AuthState.SignInStudentAsync(reg.Value!);
        return bundle;
    }

    [Fact]
    public async Task FullStateMachineMatrix_AndNotePreservation_AndAuditTrail()
    {
        using FrontendClientBundle student = await RegisterStudentAsync("FSM");
        using FrontendClientBundle admin = await LoginAdminAsync(BackendTestFixture.Admin1Email);

        // Aduan #1: Baru -> DalamProses -> Selesai (kekalkan catatan bila kosong/halimunan) -> terminal
        ApiResult<AduanResponseDto> a1 = await student.StudentAduan.CreateAsync(
            "Paip bocor tingkat 2.", BackendTestFixture.ValidPngBytes, "paip.png", "image/png", $"a1-{Guid.NewGuid():N}");
        ApiResult<AdminAduanResponseDto> f1 = await admin.Admin.GetAduanByIdRujukanAsync(a1.Value!.IdRujukan);
        Assert.True(f1.IsSuccess);

        // Lompatan tidak sah & status sama
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.Admin.UpdateAduanStatusAsync(a1.Value.IdRujukan, new UpdateAduanStatusRequestDto("Selesai", "Skip", f1.Value!.RowVersion))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.Admin.UpdateAduanStatusAsync(a1.Value.IdRujukan, new UpdateAduanStatusRequestDto("Baru", "Same", f1.Value.RowVersion))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.Admin.UpdateAduanStatusAsync(a1.Value.IdRujukan, new UpdateAduanStatusRequestDto("Ditolak", "\u200D\u200D", f1.Value.RowVersion))).StatusCode);

        // Baru -> DalamProses
        ApiResult<AdminAduanResponseDto> inProg = await admin.Admin.UpdateAduanStatusAsync(
            a1.Value.IdRujukan, new UpdateAduanStatusRequestDto("DalamProses", "Juruteknik menyemak.", f1.Value.RowVersion));
        Assert.True(inProg.IsSuccess);
        Assert.Equal(fixture.Admin1Id, inProg.Value!.UpdatedByAdminId);

        // DalamProses -> Baru ditolak; BiDi pada catatan pilihan ditolak
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.Admin.UpdateAduanStatusAsync(a1.Value.IdRujukan, new UpdateAduanStatusRequestDto("Baru", "Revert", inProg.Value.RowVersion))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.Admin.UpdateAduanStatusAsync(a1.Value.IdRujukan, new UpdateAduanStatusRequestDto("Selesai", "\u202E", inProg.Value.RowVersion))).StatusCode);

        // DalamProses -> Selesai dengan catatan halimunan mengekalkan catatan sedia ada
        ApiResult<AdminAduanResponseDto> done = await admin.Admin.UpdateAduanStatusAsync(
            a1.Value.IdRujukan, new UpdateAduanStatusRequestDto("Selesai", "\u200D\u200D", inProg.Value.RowVersion));
        Assert.True(done.IsSuccess);
        Assert.Equal("Juruteknik menyemak.", done.Value!.CatatanAdmin);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.Admin.UpdateAduanStatusAsync(a1.Value.IdRujukan, new UpdateAduanStatusRequestDto("Ditolak", "Cuba", done.Value.RowVersion))).StatusCode);

        // Aduan #2: Baru -> Ditolak dengan catatan sah -> terminal
        ApiResult<AduanResponseDto> a2 = await student.StudentAduan.CreateAsync("Aduan kedua", null, null, null, $"a2-{Guid.NewGuid():N}");
        ApiResult<AdminAduanResponseDto> f2 = await admin.Admin.GetAduanByIdRujukanAsync(a2.Value!.IdRujukan);
        ApiResult<AdminAduanResponseDto> rejected = await admin.Admin.UpdateAduanStatusAsync(
            a2.Value.IdRujukan, new UpdateAduanStatusRequestDto("Ditolak", "Di luar bidang kuasa.", f2.Value!.RowVersion));
        Assert.True(rejected.IsSuccess);
        Assert.Equal("Ditolak", rejected.Value!.Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.Admin.UpdateAduanStatusAsync(a2.Value.IdRujukan, new UpdateAduanStatusRequestDto("DalamProses", "Reopen", rejected.Value.RowVersion))).StatusCode);

        // Admin image download & security headers
        using HttpResponseMessage imgRes = await admin.HttpClient.GetAsync($"api/admin/aduan/{a1.Value.IdRujukan}/gambar");
        Assert.Equal(HttpStatusCode.OK, imgRes.StatusCode);
        Assert.Equal("nosniff", imgRes.Headers.GetValues("X-Content-Type-Options").Single());
    }

    [Fact]
    public async Task MultiAdminConcurrentPatch_ExactlyOneSucceedsAndNineteenConflict()
    {
        using FrontendClientBundle student = await RegisterStudentAsync("CON");
        using FrontendClientBundle admin1 = await LoginAdminAsync(BackendTestFixture.Admin1Email);
        using FrontendClientBundle admin2 = await LoginAdminAsync(BackendTestFixture.Admin2Email);

        ApiResult<AduanResponseDto> created = await student.StudentAduan.CreateAsync(
            "Ujian perlumbaan dua admin.", null, null, null, $"cc-{Guid.NewGuid():N}");
        ApiResult<AdminAduanResponseDto> fetched = await admin1.Admin.GetAduanByIdRujukanAsync(created.Value!.IdRujukan);
        string staleRv = fetched.Value!.RowVersion;

        TaskCompletionSource barrier = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int okCount = 0, conflictCount = 0, otherCount = 0;

        Task[] racers = new Task[20];
        for (int i = 0; i < 20; i++)
        {
            int idx = i;
            FrontendClientBundle racerAdmin = (i & 1) == 0 ? admin1 : admin2;
            string note = $"Tindakan admin #{idx + 1}";
            racers[i] = Task.Run(async () =>
            {
                await barrier.Task;
                ApiResult<AdminAduanResponseDto> res = await racerAdmin.Admin.UpdateAduanStatusAsync(
                    created.Value.IdRujukan,
                    new UpdateAduanStatusRequestDto("DalamProses", note, staleRv));

                if (res.IsSuccess) Interlocked.Increment(ref okCount);
                else if (res.IsConflict) Interlocked.Increment(ref conflictCount);
                else Interlocked.Increment(ref otherCount);
            });
        }

        barrier.SetResult();
        await Task.WhenAll(racers);

        Assert.Equal(1, okCount);
        Assert.Equal(19, conflictCount);
        Assert.Equal(0, otherCount);
    }

    [Fact]
    public async Task StudentManagement_CursorPagingNoOpDeactivateCacheInvalidationAndConflict()
    {
        using FrontendClientBundle victim = await RegisterStudentAsync("VIC");
        using FrontendClientBundle admin = await LoginAdminAsync(BackendTestFixture.Admin1Email);

        // Warm active-status cache
        Assert.True((await victim.StudentAduan.GetCursorAsync()).IsSuccess);

        // Walk admin student cursor + verify invalid cursor 400 + oversized page 200 empty
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.Admin.GetStudentsCursorAsync("!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!")).StatusCode);
        Assert.True((await admin.Admin.GetStudentsPagedAsync(int.MaxValue, 20)).Value!.Items.Count == 0);

        List<AdminPelajarResponseDto> allStudents = [];
        string? cursor = null;
        bool hasMore = true;
        int guard = 0;
        while (hasMore && guard++ < 10)
        {
            ApiResult<CursorPagedResponseDto<AdminPelajarResponseDto>> p = await admin.Admin.GetStudentsCursorAsync(cursor, 5);
            Assert.True(p.IsSuccess);
            allStudents.AddRange(p.Value!.Items);
            cursor = p.Value.NextCursor;
            hasMore = p.Value.HasMore;
        }
        Assert.Equal(allStudents.Count, allStudents.Select(s => s.Id).Distinct().Count());

        AdminPelajarResponseDto target = Assert.Single(allStudents, s => s.Id == victim.AuthState.CurrentSession!.UserId);

        // Field-accurate error key check: invalid RowVersion returns 'rowVersion'
        ApiResult<AdminPelajarResponseDto> badRv = await admin.Admin.UpdateStudentStatusAsync(
            target.Id, new UpdatePelajarStatusRequestDto(false, "invalid-rv"));
        Assert.Equal(HttpStatusCode.BadRequest, badRv.StatusCode);
        Assert.True(badRv.FieldErrors.ContainsKey("rowVersion"));

        // No-op keeps RowVersion unchanged
        ApiResult<AdminPelajarResponseDto> noOp = await admin.Admin.UpdateStudentStatusAsync(
            target.Id, new UpdatePelajarStatusRequestDto(true, target.RowVersion));
        Assert.True(noOp.IsSuccess);
        Assert.Equal(target.RowVersion, noOp.Value!.RowVersion);

        // Deactivate -> instant cache invalidation -> Frontend BearerTokenHandler auto-signs out!
        ApiResult<AdminPelajarResponseDto> deactivated = await admin.Admin.UpdateStudentStatusAsync(
            target.Id, new UpdatePelajarStatusRequestDto(false, target.RowVersion));
        Assert.True(deactivated.IsSuccess);

        ApiResult<CursorPagedResponseDto<AduanResponseDto>> blocked = await victim.StudentAduan.GetCursorAsync();
        Assert.True(blocked.IsUnauthorized);
        Assert.False(victim.AuthState.IsAuthenticated);
        Assert.True(victim.AuthState.SessionExpiredNotice);

        // Stale RowVersion conflict -> 409 and defensive cache invalidation
        ApiResult<AdminPelajarResponseDto> staleConflict = await admin.Admin.UpdateStudentStatusAsync(
            target.Id, new UpdatePelajarStatusRequestDto(true, target.RowVersion));
        Assert.True(staleConflict.IsConflict);

        // Reactivate cleanly
        ApiResult<AdminPelajarResponseDto> reactivated = await admin.Admin.UpdateStudentStatusAsync(
            target.Id, new UpdatePelajarStatusRequestDto(true, deactivated.Value!.RowVersion));
        Assert.True(reactivated.IsSuccess);
        Assert.True(reactivated.Value!.IsActive);
    }

    [Fact]
    public async Task AdminAduanListing_InvalidCursorAndOversizedIdRujukan_HandledCleanly()
    {
        using FrontendClientBundle admin = await LoginAdminAsync(BackendTestFixture.Admin1Email);

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.Admin.GetAllAduanCursorAsync("!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!", 10)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.Admin.GetAllAduanPagedAsync(1, 10, "StatusPalsu")).StatusCode);
        Assert.True((await admin.Admin.GetAduanByIdRujukanAsync(new string('X', 64))).IsNotFound);
        Assert.True((await admin.Admin.GetAllAduanPagedAsync(int.MaxValue, 10)).Value!.Items.Count == 0);
    }

    [Fact]
    public async Task UpdatePelajarStatus_MissingIsActive_ReturnsIsActiveFieldKey()
    {
        using FrontendClientBundle admin = await LoginAdminAsync(BackendTestFixture.Admin1Email);
        using HttpRequestMessage req = new(HttpMethod.Patch, $"api/admin/students/{fixture.Student1Id}/status")
        {
            Content = new StringContent("""{"rowVersion":"AAAAAAAAAAA="}""", Encoding.UTF8, "application/json")
        };
        using HttpResponseMessage res = await admin.HttpClient.SendAsync(req);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        string body = await res.Content.ReadAsStringAsync();
        Assert.Contains("isActive", body, StringComparison.OrdinalIgnoreCase);
    }
}
