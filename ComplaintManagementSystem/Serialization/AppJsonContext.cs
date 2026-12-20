using System.Text.Json.Serialization;
using ComplaintManagementSystem.Models.Admin;
using ComplaintManagementSystem.Models.Aduan;
using ComplaintManagementSystem.Models.Auth;
using ComplaintManagementSystem.Models.Common;

namespace ComplaintManagementSystem.Serialization;

[JsonSerializable(typeof(RegisterRequest))]
[JsonSerializable(typeof(LoginRequest))]
[JsonSerializable(typeof(AuthTokenResponse<PelajarProfileResponse>))]
[JsonSerializable(typeof(AdminLoginRequest))]
[JsonSerializable(typeof(AuthTokenResponse<AdminProfileResponse>))]
[JsonSerializable(typeof(AdminPelajarResponse))]
[JsonSerializable(typeof(PagedResponse<AdminPelajarResponse>))]
[JsonSerializable(typeof(UpdatePelajarStatusRequest))]
[JsonSerializable(typeof(AdminAduanResponse))]
[JsonSerializable(typeof(PagedResponse<AdminAduanResponse>))]
[JsonSerializable(typeof(UpdateAduanStatusRequest))]
[JsonSerializable(typeof(DatabaseHealthResponse))]
[JsonSerializable(typeof(AduanResponse))]
[JsonSerializable(typeof(PagedResponse<AduanResponse>))]
internal sealed partial class AppJsonContext : JsonSerializerContext;
