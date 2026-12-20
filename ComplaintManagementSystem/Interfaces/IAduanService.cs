using ComplaintManagementSystem.Models.Admin;
using ComplaintManagementSystem.Models.Aduan;
using ComplaintManagementSystem.Models.Common;

namespace ComplaintManagementSystem.Interfaces;

public interface IAduanService
{
    Task<ServiceResult<AduanResponse>> CreateAsync(
        Guid pelajarId,
        string? description,
        ImageUploadInput? gambar,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<PagedResponse<AduanResponse>>> GetByPelajarAsync(
        Guid pelajarId,
        int page,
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
