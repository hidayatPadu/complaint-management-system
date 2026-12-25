using System.Net;
using ComplaintManagementSystem.Backend.Configuration;
using ComplaintManagementSystem.Frontend.Models.Auth;
using ComplaintManagementSystem.Frontend.Models.Common;
using ComplaintManagementSystem.IntegrationTests.Infrastructure;
using Xunit;

namespace ComplaintManagementSystem.IntegrationTests.Tests;

[Collection("BackendSql")]
public sealed class AuthIntegrationTests(BackendTestFixture fixture)
{
    [Fact]
    public async Task RegisterStudent_ValidAndDuplicateAndInvalidInputs()
    {
        using FrontendClientBundle frontend = fixture.CreateFrontendClientBundle();
        string uniqueTag = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        RegisterRequestDto valid = new(
            NoMatrik: $"REG{uniqueTag}",
            Email: $"reg.{uniqueTag.ToLowerInvariant()}@cms.edu.my",
            Nama: "Pelajar Baharu Sah",
            DateOfBirth: new DateOnly(2005, 3, 10),
            Password: "ValidPassword!1");

        ApiResult<AuthTokenResponseDto<PelajarProfileDto>> created = await frontend.Auth.RegisterStudentAsync(valid);
        Assert.True(created.IsSuccess);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        ApiResult<AuthTokenResponseDto<PelajarProfileDto>> duplicate = await frontend.Auth.RegisterStudentAsync(valid);
        Assert.True(duplicate.IsConflict);

        RegisterRequestDto invisibleName = valid with
        {
            NoMatrik = $"INV{uniqueTag}",
            Email = $"inv.{uniqueTag.ToLowerInvariant()}@cms.edu.my",
            Nama = "\u200D\u200D"
        };
        ApiResult<AuthTokenResponseDto<PelajarProfileDto>> invisibleResult = await frontend.Auth.RegisterStudentAsync(invisibleName);
        Assert.Equal(HttpStatusCode.BadRequest, invisibleResult.StatusCode);

        RegisterRequestDto invalidAge = valid with
        {
            NoMatrik = $"AGE{uniqueTag}",
            Email = $"age.{uniqueTag.ToLowerInvariant()}@cms.edu.my",
            DateOfBirth = new DateOnly(2020, 1, 1)
        };
        ApiResult<AuthTokenResponseDto<PelajarProfileDto>> ageResult = await frontend.Auth.RegisterStudentAsync(invalidAge);
        Assert.Equal(HttpStatusCode.BadRequest, ageResult.StatusCode);
    }

    [Fact]
    public async Task LoginStudent_WorksWithNoMatrikAndEmail_AndRejectsWrongPassword()
    {
        using FrontendClientBundle frontend = fixture.CreateFrontendClientBundle();

        ApiResult<AuthTokenResponseDto<PelajarProfileDto>> byMatrik =
            await frontend.Auth.LoginStudentAsync(new LoginRequestDto(BackendTestFixture.Student1NoMatrik, BackendTestFixture.SeedPassword));
        Assert.True(byMatrik.IsSuccess);

        ApiResult<AuthTokenResponseDto<PelajarProfileDto>> byEmail =
            await frontend.Auth.LoginStudentAsync(new LoginRequestDto(BackendTestFixture.Student1Email, BackendTestFixture.SeedPassword));
        Assert.True(byEmail.IsSuccess);

        ApiResult<AuthTokenResponseDto<PelajarProfileDto>> wrong =
            await frontend.Auth.LoginStudentAsync(new LoginRequestDto(BackendTestFixture.Student1Email, "WrongPass!123"));
        Assert.True(wrong.IsUnauthorized);
    }

    [Fact]
    public async Task Rbac_StudentCannotAccessAdmin_AndAdminCannotAccessStudent()
    {
        using HttpClient studentClient = fixture.CreateAuthorizedRawClient(
            fixture.Student1Id,
            "Pelajar Integrasi Satu",
            AppPolicies.RolePelajar);
        using HttpResponseMessage studentToAdmin = await studentClient.GetAsync("/api/admin/aduan");
        Assert.Equal(HttpStatusCode.Forbidden, studentToAdmin.StatusCode);

        using HttpClient adminClient = fixture.CreateAuthorizedRawClient(
            fixture.AdminId,
            "Admin Integrasi",
            AppPolicies.RoleAdmin);
        using HttpResponseMessage adminToStudent = await adminClient.GetAsync("/api/student/aduan");
        Assert.Equal(HttpStatusCode.Forbidden, adminToStudent.StatusCode);
    }
}

