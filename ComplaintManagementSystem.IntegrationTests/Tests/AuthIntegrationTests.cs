using System.Net;
using System.Text;
using ComplaintManagementSystem.Backend.Configuration;
using ComplaintManagementSystem.Backend.Data;
using ComplaintManagementSystem.Backend.Data.Entities;
using ComplaintManagementSystem.Frontend.Models.Auth;
using ComplaintManagementSystem.Frontend.Models.Common;
using ComplaintManagementSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace ComplaintManagementSystem.IntegrationTests.Tests;

[Collection("BackendSql")]
public sealed class AuthIntegrationTests(BackendTestFixture fixture)
{
    [Fact]
    public async Task RegisterStudent_ValidDuplicateAndValidationBoundaries()
    {
        using FrontendClientBundle frontend = fixture.CreateFrontendClientBundle();
        string tag = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        DateOnly todayMyt = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(8)).DateTime);

        RegisterRequestDto valid = new(
            NoMatrik: $"REG{tag}",
            Email: $"reg.{tag.ToLowerInvariant()}@cms.edu.my",
            Nama: "Pelajar Baharu Sah",
            DateOfBirth: todayMyt.AddYears(-15), // tepat umur minimum 15
            Password: "ValidPassword!1");

        ApiResult<AuthTokenResponseDto<PelajarProfileDto>> created = await frontend.Auth.RegisterStudentAsync(valid);
        Assert.True(created.IsSuccess);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        // Umur maksimum tepat 100 tahun diterima
        RegisterRequestDto maxAge = valid with
        {
            NoMatrik = $"MAX{tag}",
            Email = $"max.{tag.ToLowerInvariant()}@cms.edu.my",
            DateOfBirth = todayMyt.AddYears(-100)
        };
        Assert.True((await frontend.Auth.RegisterStudentAsync(maxAge)).IsSuccess);

        // Duplicate NoMatrik & duplicate Email -> 409
        Assert.True((await frontend.Auth.RegisterStudentAsync(valid with { Email = $"other.{tag.ToLowerInvariant()}@cms.edu.my" })).IsConflict);
        Assert.True((await frontend.Auth.RegisterStudentAsync(valid with { NoMatrik = $"DUP{tag}" })).IsConflict);

        // Had umur luar julat, nama halimunan, nama BiDi, kata laluan lemah, NoMatrik tak sah -> 400
        Assert.Equal(HttpStatusCode.BadRequest, (await frontend.Auth.RegisterStudentAsync(valid with { NoMatrik = $"A1{tag}", Email = $"a1.{tag}@cms.edu.my", DateOfBirth = todayMyt.AddYears(-14) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await frontend.Auth.RegisterStudentAsync(valid with { NoMatrik = $"A2{tag}", Email = $"a2.{tag}@cms.edu.my", DateOfBirth = todayMyt.AddYears(-101) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await frontend.Auth.RegisterStudentAsync(valid with { NoMatrik = $"I1{tag}", Email = $"i1.{tag}@cms.edu.my", Nama = "\u200D\u200D" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await frontend.Auth.RegisterStudentAsync(valid with { NoMatrik = $"B1{tag}", Email = $"b1.{tag}@cms.edu.my", Nama = "Ali\u202EAbu" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await frontend.Auth.RegisterStudentAsync(valid with { NoMatrik = $"P1{tag}", Email = $"p1.{tag}@cms.edu.my", Password = "weakpassword" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await frontend.Auth.RegisterStudentAsync(valid with { NoMatrik = "BAD SPACE", Email = $"n1.{tag}@cms.edu.my" })).StatusCode);
    }

    [Fact]
    public async Task LoginStudentAndAdmin_ValidInactiveWrongPasswordAndNullByte()
    {
        using FrontendClientBundle frontend = fixture.CreateFrontendClientBundle();

        Assert.True((await frontend.Auth.LoginStudentAsync(new LoginRequestDto(BackendTestFixture.Student1NoMatrik.ToLowerInvariant(), BackendTestFixture.SeedPassword))).IsSuccess);
        Assert.True((await frontend.Auth.LoginStudentAsync(new LoginRequestDto(BackendTestFixture.Student1Email.ToUpperInvariant(), BackendTestFixture.SeedPassword))).IsSuccess);
        Assert.True((await frontend.Auth.LoginStudentAsync(new LoginRequestDto(BackendTestFixture.Student1Email, "WrongPass!123"))).IsUnauthorized);
        Assert.True((await frontend.Auth.LoginStudentAsync(new LoginRequestDto(BackendTestFixture.InactiveStudentEmail, BackendTestFixture.SeedPassword))).IsUnauthorized);
        Assert.True((await frontend.Auth.LoginStudentAsync(new LoginRequestDto("bad\0id", BackendTestFixture.SeedPassword))).IsUnauthorized);

        Assert.True((await frontend.Auth.LoginAdminAsync(new AdminLoginRequestDto(BackendTestFixture.Admin1Email, BackendTestFixture.SeedPassword))).IsSuccess);
        Assert.True((await frontend.Auth.LoginAdminAsync(new AdminLoginRequestDto(BackendTestFixture.Admin1Email, "WrongPass!123"))).IsUnauthorized);
        Assert.True((await frontend.Auth.LoginAdminAsync(new AdminLoginRequestDto(BackendTestFixture.InactiveAdminEmail, BackendTestFixture.SeedPassword))).IsUnauthorized);
    }

    [Fact]
    public async Task LegacyIdentityV2PasswordHash_AutoRehashesOnLoginForStudentAndAdmin()
    {
        string tag = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        string studentEmail = $"rehash.s.{tag.ToLowerInvariant()}@cms.edu.my";
        string adminEmail = $"rehash.a.{tag.ToLowerInvariant()}@cms.edu.my";
        const string plainPassword = "RehashPassword!123";

        PasswordHasher<Pelajar> v2StudentHasher = new(Options.Create(new PasswordHasherOptions { CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV2 }));
        PasswordHasher<Admin> v2AdminHasher = new(Options.Create(new PasswordHasherOptions { CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV2 }));

        Guid studentId = Guid.CreateVersion7();
        Guid adminId = Guid.CreateVersion7();
        string legacyStudentHash;
        string legacyAdminHash;

        using (IServiceScope scope = fixture.CreateDbScope())
        {
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Pelajar s = new()
            {
                Id = studentId, NoMatrik = $"RH{tag}", Email = studentEmail, Nama = "Pelajar Rehash",
                DateOfBirth = new DateOnly(2004, 1, 1), IsActive = true, CreatedAtUtc = DateTime.UtcNow
            };
            legacyStudentHash = v2StudentHasher.HashPassword(s, plainPassword);
            s.PasswordHash = legacyStudentHash;

            Admin a = new()
            {
                Id = adminId, Email = adminEmail, Nama = "Admin Rehash",
                IsActive = true, CreatedAtUtc = DateTime.UtcNow
            };
            legacyAdminHash = v2AdminHasher.HashPassword(a, plainPassword);
            a.PasswordHash = legacyAdminHash;

            db.Pelajar.Add(s);
            db.Admin.Add(a);
            await db.SaveChangesAsync();
        }

        using FrontendClientBundle frontend = fixture.CreateFrontendClientBundle();
        Assert.True((await frontend.Auth.LoginStudentAsync(new LoginRequestDto(studentEmail, plainPassword))).IsSuccess);
        Assert.True((await frontend.Auth.LoginAdminAsync(new AdminLoginRequestDto(adminEmail, plainPassword))).IsSuccess);

        using (IServiceScope verifyScope = fixture.CreateDbScope())
        {
            AppDbContext db = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
            Pelajar updatedStudent = await db.Pelajar.AsNoTracking().SingleAsync(p => p.Id == studentId);
            Admin updatedAdmin = await db.Admin.AsNoTracking().SingleAsync(a => a.Id == adminId);

            Assert.NotEqual(legacyStudentHash, updatedStudent.PasswordHash);
            Assert.NotNull(updatedStudent.UpdatedAtUtc);
            Assert.NotEqual(legacyAdminHash, updatedAdmin.PasswordHash);
            Assert.NotNull(updatedAdmin.UpdatedAtUtc);
        }
    }

    [Fact]
    public async Task RbacAndJwtHardening_EnforceIsolationAndRejectTamperedOrInactiveTokens()
    {
        using HttpClient anon = fixture.CreateRawClient(fixture.NextClientIp());
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/student/aduan")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/admin/aduan")).StatusCode);

        using HttpClient studentClient = fixture.CreateAuthorizedRawClient(fixture.Student1Id, "S1", AppPolicies.RolePelajar);
        Assert.Equal(HttpStatusCode.Forbidden, (await studentClient.GetAsync("/api/admin/aduan")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await studentClient.GetAsync("/api/admin/students")).StatusCode);

        using HttpClient adminClient = fixture.CreateAuthorizedRawClient(fixture.Admin1Id, "A1", AppPolicies.RoleAdmin);
        Assert.Equal(HttpStatusCode.Forbidden, (await adminClient.GetAsync("/api/student/aduan")).StatusCode);

        using HttpClient inactiveAdminClient = fixture.CreateAuthorizedRawClient(fixture.InactiveAdminId, "DeadAdmin", AppPolicies.RoleAdmin);
        Assert.Equal(HttpStatusCode.Unauthorized, (await inactiveAdminClient.GetAsync("/api/admin/aduan")).StatusCode);

        // Tampered JWT
        string validToken = fixture.IssueToken(fixture.Student1Id, "S1", AppPolicies.RolePelajar);
        string tamperedToken = validToken[..^2] + (validToken.EndsWith("A") ? "BB" : "AA");
        using HttpClient tamperedClient = fixture.CreateRawClient(fixture.NextClientIp());
        tamperedClient.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", tamperedToken);
        Assert.Equal(HttpStatusCode.Unauthorized, (await tamperedClient.GetAsync("/api/student/aduan")).StatusCode);
    }

    [Fact]
    public async Task AuthRateLimits_EnforceRegister5PerMinAndLogin10PerMin()
    {
        string regIp = fixture.NextClientIp();
        using HttpClient regClient = fixture.CreateRawClient(regIp);
        for (int i = 0; i < 6; i++)
        {
            using HttpResponseMessage res = await regClient.PostAsync(
                "/api/student/register",
                new StringContent("""{"noMatrik":"X","email":"bad","nama":"X"}""", Encoding.UTF8, "application/json"));
            if (i < 5)
            {
                Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
            }
            else
            {
                Assert.Equal(HttpStatusCode.TooManyRequests, res.StatusCode);
                Assert.NotNull(res.Headers.RetryAfter);
            }
        }

        string loginIp = fixture.NextClientIp();
        using HttpClient loginClient = fixture.CreateRawClient(loginIp);
        for (int i = 0; i < 11; i++)
        {
            using HttpResponseMessage res = await loginClient.PostAsync(
                "/api/student/login",
                new StringContent("""{"identifier":"nobody@cms.edu.my","password":"WrongPassword!1"}""", Encoding.UTF8, "application/json"));
            if (i < 10)
            {
                Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
            }
            else
            {
                Assert.Equal(HttpStatusCode.TooManyRequests, res.StatusCode);
                Assert.NotNull(res.Headers.RetryAfter);
            }
        }
    }
}
