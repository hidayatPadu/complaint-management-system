using ComplaintManagementSystem.Frontend.Models.Admin;
using ComplaintManagementSystem.Frontend.Models.Aduan;
using ComplaintManagementSystem.Frontend.Models.Common;

namespace ComplaintManagementSystem.Frontend.Interfaces;

public interface IAdminApiClient
{
    Task<ApiResult<PagedResponseDto<AdminAduanResponseDto>>> GetAllAduanPagedAsync(
        int page = 1,
        int pageSize = 20,
        string? status = null,
        CancellationToken cancellationToken = default);

    Task<ApiResult<CursorPagedResponseDto<AdminAduanResponseDto>>> GetAllAduanCursorAsync(
        string? cursor = null,
        int pageSize = 20,
        string? status = null,
        CancellationToken cancellationToken = default);

    Task<ApiResult<AdminAduanResponseDto>> GetAduanByIdRujukanAsync(
        string idRujukan,
        CancellationToken cancellationToken = default);

    Task<ApiResult<ImageBinaryContent>> GetAduanGambarAsync(
        string idRujukan,
        CancellationToken cancellationToken = default);

    Task<ApiResult<AdminAduanResponseDto>> UpdateAduanStatusAsync(
        string idRujukan,
        UpdateAduanStatusRequestDto request,
        CancellationToken cancellationToken = default);

    Task<ApiResult<PagedResponseDto<AdminPelajarResponseDto>>> GetStudentsPagedAsync(
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);

    Task<ApiResult<CursorPagedResponseDto<AdminPelajarResponseDto>>> GetStudentsCursorAsync(
        string? cursor = null,
        int pageSize = 20,
        CancellationToken cancellationToken = default);

    Task<ApiResult<AdminPelajarResponseDto>> UpdateStudentStatusAsync(
        Guid pelajarId,
        UpdatePelajarStatusRequestDto request,
        CancellationToken cancellationToken = default);
}

