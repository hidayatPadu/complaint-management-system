using System.Text.Json;
using ComplaintManagementSystem.Frontend.Models.Admin;
using ComplaintManagementSystem.Frontend.Models.Aduan;
using ComplaintManagementSystem.Frontend.Models.Auth;
using ComplaintManagementSystem.Frontend.Models.Common;
using ComplaintManagementSystem.Frontend.Serialization;
using Xunit;

namespace ComplaintManagementSystem.UnitTests.Frontend.Models;

public sealed class UserSessionAndJsonTests
{
    [Fact]
    public void UserSession_IsExpired_HandlesPastExactFutureAndEmptyToken()
    {
        DateTime now = new(2026, 12, 27, 6, 0, 0, DateTimeKind.Utc);
        Guid userId = Guid.NewGuid();

        UserSession past = new("tok", now.AddSeconds(-1), UserSession.RolePelajar, userId, "Ali", "ali@edu.my", "S1");
        UserSession exact = new("tok", now, UserSession.RolePelajar, userId, "Ali", "ali@edu.my", "S1");
        UserSession future = new("tok", now.AddMinutes(1), UserSession.RolePelajar, userId, "Ali", "ali@edu.my", "S1");
        UserSession emptyTok = new("", now.AddHours(1), UserSession.RolePelajar, userId, "Ali", "ali@edu.my", "S1");

        Assert.True(past.IsExpired(now));
        Assert.True(exact.IsExpired(now));
        Assert.False(future.IsExpired(now));
        Assert.True(emptyTok.IsExpired(now));
    }

    [Fact]
    public void FrontendJsonContext_RoundTripsAllDtosCaseInsensitively()
    {
        DateTime now = new(2026, 12, 27, 6, 0, 0, DateTimeKind.Utc);
        Guid id = Guid.CreateVersion7();

        UserSession session = new("jwt", now.AddHours(1), UserSession.RoleAdmin, id, "Admin", "a@edu.my");
        string sessionJson = JsonSerializer.Serialize(session, FrontendJsonContext.Default.UserSession);
        Assert.Equal(session, JsonSerializer.Deserialize(sessionJson, FrontendJsonContext.Default.UserSession));

        string pascalJson = """{"Status":"Connected","Database":"SqlServer"}""";
        DatabaseHealthResponseDto? health = JsonSerializer.Deserialize(pascalJson, FrontendJsonContext.Default.DatabaseHealthResponseDto);
        Assert.Equal("Connected", health!.Status);

        UpdateAduanStatusRequestDto statusReq = new("Ditolak", "Tiada bukti", "AAAAAAAAAQE=");
        string statusJson = JsonSerializer.Serialize(statusReq, FrontendJsonContext.Default.UpdateAduanStatusRequestDto);
        Assert.Contains("\"catatanAdmin\":\"Tiada bukti\"", statusJson);
        Assert.Equal(statusReq, JsonSerializer.Deserialize(statusJson, FrontendJsonContext.Default.UpdateAduanStatusRequestDto));

        UpdatePelajarStatusRequestDto pelajarReq = new(false, "AAAAAAAAAQE=");
        string pReqJson = JsonSerializer.Serialize(pelajarReq, FrontendJsonContext.Default.UpdatePelajarStatusRequestDto);
        Assert.Equal(pelajarReq, JsonSerializer.Deserialize(pReqJson, FrontendJsonContext.Default.UpdatePelajarStatusRequestDto));

        AdminPelajarResponseDto pelajar = new(id, "S20260001", "s@edu.my", "Siti", new DateOnly(2004, 1, 2), true, now, null, "AAAAAAAAAQE=");
        PagedResponseDto<AdminPelajarResponseDto> pagedPelajar = new([pelajar], 1, 15, 1);
        string ppJson = JsonSerializer.Serialize(pagedPelajar, FrontendJsonContext.Default.PagedResponseDtoAdminPelajarResponseDto);
        Assert.Equal(pelajar, Assert.Single(JsonSerializer.Deserialize(ppJson, FrontendJsonContext.Default.PagedResponseDtoAdminPelajarResponseDto)!.Items));

        AduanResponseDto aduan = new(id, "ADN-2026-1234", id, "Paip bocor", "Baru", null, false, null, now, null);
        CursorPagedResponseDto<AduanResponseDto> cursorAduan = new([aduan], 15, "next", true);
        string caJson = JsonSerializer.Serialize(cursorAduan, FrontendJsonContext.Default.CursorPagedResponseDtoAduanResponseDto);
        Assert.Equal(aduan, Assert.Single(JsonSerializer.Deserialize(caJson, FrontendJsonContext.Default.CursorPagedResponseDtoAduanResponseDto)!.Items));
    }
}

