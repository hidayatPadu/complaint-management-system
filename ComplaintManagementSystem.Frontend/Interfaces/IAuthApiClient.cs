using ComplaintManagementSystem.Frontend.Models.Auth;
using ComplaintManagementSystem.Frontend.Models.Common;

namespace ComplaintManagementSystem.Frontend.Interfaces;

public interface IAuthApiClient
{
    Task<ApiResult<AuthTokenResponseDto<PelajarProfileDto>>> RegisterStudentAsync(
        RegisterRequestDto request,
        CancellationToken cancellationToken = default);

    Task<ApiResult<AuthTokenResponseDto<PelajarProfileDto>>> LoginStudentAsync(
        LoginRequestDto request,
        CancellationToken cancellationToken = default);

    Task<ApiResult<AuthTokenResponseDto<AdminProfileDto>>> LoginAdminAsync(
        AdminLoginRequestDto request,
        CancellationToken cancellationToken = default);
}

