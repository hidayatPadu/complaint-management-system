using ComplaintManagementSystem.Backend.Models.Auth;
using ComplaintManagementSystem.Backend.Models.Common;

namespace ComplaintManagementSystem.Backend.Interfaces;

public interface IAuthService
{
    Task<ServiceResult<AuthTokenResponse<PelajarProfileResponse>>> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<AuthTokenResponse<PelajarProfileResponse>>> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default);
}
