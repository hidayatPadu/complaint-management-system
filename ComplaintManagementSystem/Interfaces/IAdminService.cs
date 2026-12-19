using ComplaintManagementSystem.Models.Admin;
using ComplaintManagementSystem.Models.Auth;
using ComplaintManagementSystem.Models.Common;

namespace ComplaintManagementSystem.Interfaces;

public interface IAdminService
{
    Task<ServiceResult<AuthTokenResponse<AdminProfileResponse>>> LoginAsync(
        AdminLoginRequest request,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<AdminPelajarResponse>> CreatePelajarAsync(
        Guid adminId,
        CreatePelajarRequest request,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<PagedResponse<AdminPelajarResponse>>> GetPelajarListAsync(
        Guid adminId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<AdminPelajarResponse>> UpdatePelajarStatusAsync(
        Guid adminId,
        Guid pelajarId,
        bool isActive,
        CancellationToken cancellationToken = default);
}
