using ComplaintManagementSystem.Backend.Models.Admin;
using ComplaintManagementSystem.Backend.Models.Auth;
using ComplaintManagementSystem.Backend.Models.Common;

namespace ComplaintManagementSystem.Backend.Interfaces;

public interface IAdminService
{
    Task<ServiceResult<AuthTokenResponse<AdminProfileResponse>>> LoginAsync(
        AdminLoginRequest request,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<PagedResponse<AdminPelajarResponse>>> GetPelajarListAsync(
        Guid adminId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<CursorPagedResponse<AdminPelajarResponse>>> GetPelajarCursorListAsync(
        Guid adminId,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<AdminPelajarResponse>> UpdatePelajarStatusAsync(
        Guid adminId,
        Guid pelajarId,
        UpdatePelajarStatusRequest request,
        CancellationToken cancellationToken = default);
}
