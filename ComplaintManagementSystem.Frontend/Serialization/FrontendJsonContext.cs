using System.Text.Json.Serialization;
using ComplaintManagementSystem.Frontend.Models.Admin;
using ComplaintManagementSystem.Frontend.Models.Aduan;
using ComplaintManagementSystem.Frontend.Models.Auth;
using ComplaintManagementSystem.Frontend.Models.Common;

namespace ComplaintManagementSystem.Frontend.Serialization;

[JsonSourceGenerationOptions(
    PropertyNameCaseInsensitive = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(UserSession))]
[JsonSerializable(typeof(RegisterRequestDto))]
[JsonSerializable(typeof(LoginRequestDto))]
[JsonSerializable(typeof(AdminLoginRequestDto))]
[JsonSerializable(typeof(AuthTokenResponseDto<PelajarProfileDto>))]
[JsonSerializable(typeof(AuthTokenResponseDto<AdminProfileDto>))]
[JsonSerializable(typeof(AduanResponseDto))]
[JsonSerializable(typeof(PagedResponseDto<AduanResponseDto>))]
[JsonSerializable(typeof(CursorPagedResponseDto<AduanResponseDto>))]
[JsonSerializable(typeof(AdminAduanResponseDto))]
[JsonSerializable(typeof(PagedResponseDto<AdminAduanResponseDto>))]
[JsonSerializable(typeof(CursorPagedResponseDto<AdminAduanResponseDto>))]
[JsonSerializable(typeof(AdminPelajarResponseDto))]
[JsonSerializable(typeof(PagedResponseDto<AdminPelajarResponseDto>))]
[JsonSerializable(typeof(CursorPagedResponseDto<AdminPelajarResponseDto>))]
[JsonSerializable(typeof(UpdateAduanStatusRequestDto))]
[JsonSerializable(typeof(UpdatePelajarStatusRequestDto))]
[JsonSerializable(typeof(DatabaseHealthResponseDto))]
[JsonSerializable(typeof(RateLimitErrorResponseDto))]
internal sealed partial class FrontendJsonContext : JsonSerializerContext;

