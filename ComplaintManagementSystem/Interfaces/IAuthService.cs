using ComplaintManagementSystem.Models.Auth;
using ComplaintManagementSystem.Models.Common;

namespace ComplaintManagementSystem.Interfaces;

public interface IAuthService
{
    Task<ServiceResult<AuthTokenResponse<PelajarProfileResponse>>> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default);

    Task<PelajarProfileResponse?> GetProfileAsync(
        Guid pelajarId,
        CancellationToken cancellationToken = default);
}
