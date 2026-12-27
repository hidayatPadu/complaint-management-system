using System.Text.Json;
using ComplaintManagementSystem.Backend.Models.Admin;
using ComplaintManagementSystem.Backend.Models.Aduan;
using ComplaintManagementSystem.Backend.Models.Auth;
using ComplaintManagementSystem.Backend.Models.Common;
using ComplaintManagementSystem.Backend.Serialization;
using Xunit;

namespace ComplaintManagementSystem.UnitTests.Backend.Serialization;

public sealed class AppJsonContextTests
{
    [Fact]
    public void RateLimitErrorResponse_SerializesAsCamelCase()
    {
        RateLimitErrorResponse payload = new("Terlalu banyak permintaan", "Tunggu 12 saat.", 429, 12);

        string json = JsonSerializer.Serialize(payload, AppJsonContext.Default.RateLimitErrorResponse);

        Assert.Contains("\"title\":", json);
        Assert.Contains("\"detail\":", json);
        Assert.Contains("\"status\":429", json);
        Assert.Contains("\"retryAfterSeconds\":12", json);

        RateLimitErrorResponse? roundTrip = JsonSerializer.Deserialize(json, AppJsonContext.Default.RateLimitErrorResponse);
        Assert.Equal(payload, roundTrip);
    }

    [Fact]
    public void PagedAndCursorAndAuthResponses_RoundTripViaSourceGenerator()
    {
        Guid id = Guid.CreateVersion7();
        Guid userId = Guid.CreateVersion7();
        Guid adminId = Guid.CreateVersion7();
        DateTime now = new(2026, 12, 27, 6, 30, 0, DateTimeKind.Utc);

        AduanResponse studentAduan = new(
            id, "ADN-2026-TEST0001", userId, "Lampu rosak", "Baru", null, false, null, now, null);
        PagedResponse<AduanResponse> paged = new([studentAduan], 1, 20, 1);

        string pagedJson = JsonSerializer.Serialize(paged, AppJsonContext.Default.PagedResponseAduanResponse);
        Assert.Contains("\"idRujukan\":\"ADN-2026-TEST0001\"", pagedJson);
        PagedResponse<AduanResponse>? pagedBack = JsonSerializer.Deserialize(pagedJson, AppJsonContext.Default.PagedResponseAduanResponse);
        Assert.Equal(studentAduan, Assert.Single(pagedBack!.Items));

        AdminAduanResponse adminAduan = new(
            id, "ADN-2026-TEST0001", userId, "S20260001", "Ali", "Lampu rosak",
            "DalamProses", "Semak", true, "/api/admin/aduan/ADN-2026-TEST0001/gambar",
            now, now, "AAAAAAAAAQE=", adminId);
        CursorPagedResponse<AdminAduanResponse> cursor = new([adminAduan], 20, "cursor123", true);

        string cursorJson = JsonSerializer.Serialize(cursor, AppJsonContext.Default.CursorPagedResponseAdminAduanResponse);
        Assert.Contains("\"hasMore\":true", cursorJson);
        Assert.Contains("\"nextCursor\":\"cursor123\"", cursorJson);
        CursorPagedResponse<AdminAduanResponse>? cursorBack =
            JsonSerializer.Deserialize(cursorJson, AppJsonContext.Default.CursorPagedResponseAdminAduanResponse);
        Assert.Equal(adminAduan, Assert.Single(cursorBack!.Items));

        AuthTokenResponse<PelajarProfileResponse> studentAuth = new(
            "tok-s", now.AddHours(1), new PelajarProfileResponse(userId, "S20260001", "ali@edu.my", "Ali"));
        string authJson = JsonSerializer.Serialize(studentAuth, AppJsonContext.Default.AuthTokenResponsePelajarProfileResponse);
        Assert.Contains("\"accessToken\":\"tok-s\"", authJson);
        Assert.Equal(studentAuth, JsonSerializer.Deserialize(authJson, AppJsonContext.Default.AuthTokenResponsePelajarProfileResponse));

        AdminPelajarResponse pelajar = new(userId, "S20260001", "ali@edu.my", "Ali", new DateOnly(2004, 5, 1), true, now, null, "AAAAAAAAAQE=");
        CursorPagedResponse<AdminPelajarResponse> pelajarCursor = new([pelajar], 15, null, false);
        string pJson = JsonSerializer.Serialize(pelajarCursor, AppJsonContext.Default.CursorPagedResponseAdminPelajarResponse);
        Assert.Equal(pelajar, Assert.Single(JsonSerializer.Deserialize(pJson, AppJsonContext.Default.CursorPagedResponseAdminPelajarResponse)!.Items));

        DatabaseHealthResponse health = new("Connected", "SqlServer");
        string hJson = JsonSerializer.Serialize(health, AppJsonContext.Default.DatabaseHealthResponse);
        Assert.Equal(health, JsonSerializer.Deserialize(hJson, AppJsonContext.Default.DatabaseHealthResponse));
    }
}

