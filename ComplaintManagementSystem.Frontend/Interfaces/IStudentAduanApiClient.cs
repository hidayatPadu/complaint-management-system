using ComplaintManagementSystem.Frontend.Models.Aduan;
using ComplaintManagementSystem.Frontend.Models.Common;

namespace ComplaintManagementSystem.Frontend.Interfaces;

public interface IStudentAduanApiClient
{
    Task<ApiResult<AduanResponseDto>> CreateAsync(
        string description,
        byte[]? imageBytes,
        string? imageFileName,
        string? imageContentType,
        string? idempotencyKey,
        CancellationToken cancellationToken = default);

    Task<ApiResult<PagedResponseDto<AduanResponseDto>>> GetPagedAsync(
        int page = 1,
        int pageSize = 20,
        string? status = null,
        CancellationToken cancellationToken = default);

    Task<ApiResult<CursorPagedResponseDto<AduanResponseDto>>> GetCursorAsync(
        string? cursor = null,
        int pageSize = 20,
        string? status = null,
        CancellationToken cancellationToken = default);

    Task<ApiResult<AduanResponseDto>> GetByIdRujukanAsync(
        string idRujukan,
        CancellationToken cancellationToken = default);

    Task<ApiResult<ImageBinaryContent>> GetGambarAsync(
        string idRujukan,
        CancellationToken cancellationToken = default);
}

