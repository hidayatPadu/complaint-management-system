using System.Text.Json.Serialization;
using ComplaintManagementSystem.Backend.Models.Admin;
using ComplaintManagementSystem.Backend.Models.Aduan;
using ComplaintManagementSystem.Backend.Models.Auth;
using ComplaintManagementSystem.Backend.Models.Common;

namespace ComplaintManagementSystem.Backend.Serialization;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(RegisterRequest))]
[JsonSerializable(typeof(LoginRequest))]
[JsonSerializable(typeof(AuthTokenResponse<PelajarProfileResponse>))]
[JsonSerializable(typeof(AdminLoginRequest))]
[JsonSerializable(typeof(AuthTokenResponse<AdminProfileResponse>))]
[JsonSerializable(typeof(AdminPelajarResponse))]
[JsonSerializable(typeof(PagedResponse<AdminPelajarResponse>))]
[JsonSerializable(typeof(CursorPagedResponse<AdminPelajarResponse>))]
[JsonSerializable(typeof(UpdatePelajarStatusRequest))]
[JsonSerializable(typeof(AdminAduanResponse))]
[JsonSerializable(typeof(PagedResponse<AdminAduanResponse>))]
[JsonSerializable(typeof(CursorPagedResponse<AdminAduanResponse>))]
[JsonSerializable(typeof(UpdateAduanStatusRequest))]
[JsonSerializable(typeof(DatabaseHealthResponse))]
[JsonSerializable(typeof(RateLimitErrorResponse))]
[JsonSerializable(typeof(AduanResponse))]
[JsonSerializable(typeof(PagedResponse<AduanResponse>))]
[JsonSerializable(typeof(CursorPagedResponse<AduanResponse>))]
internal sealed partial class AppJsonContext : JsonSerializerContext;
