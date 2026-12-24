using ComplaintManagementSystem.Backend.Models.Admin;
using ComplaintManagementSystem.Backend.Models.Aduan;
using ComplaintManagementSystem.Backend.Models.Common;

namespace ComplaintManagementSystem.Backend.Interfaces;

public interface IAduanService
{
    Task<ServiceResult<AduanResponse>> CreateAsync(
        Guid pelajarId,
        string? description,
        ImageUploadInput? gambar,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<PagedResponse<AduanResponse>>> GetByPelajarAsync(
        Guid pelajarId,
        int page,
        int pageSize,
        string? status = null,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<CursorPagedResponse<AduanResponse>>> GetByPelajarCursorAsync(
        Guid pelajarId,
        string? cursor,
        int pageSize,
        string? status = null,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<AduanResponse>> GetByIdRujukanAsync(
        Guid pelajarId,
        string idRujukan,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<AduanImageResult>> OpenGambarAsync(
        Guid pelajarId,
        string idRujukan,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<PagedResponse<AdminAduanResponse>>> GetAllForAdminAsync(
        Guid adminId,
        int page,
        int pageSize,
        string? status = null,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<CursorPagedResponse<AdminAduanResponse>>> GetAllForAdminCursorAsync(
        Guid adminId,
        string? cursor,
        int pageSize,
        string? status = null,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<AdminAduanResponse>> GetByIdRujukanForAdminAsync(
        Guid adminId,
        string idRujukan,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<AduanImageResult>> OpenGambarForAdminAsync(
        Guid adminId,
        string idRujukan,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<AdminAduanResponse>> UpdateStatusAsync(
        Guid adminId,
        string idRujukan,
        UpdateAduanStatusRequest request,
        CancellationToken cancellationToken = default);
}
