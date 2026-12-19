using ComplaintManagementSystem.Models;

namespace ComplaintManagementSystem.Interfaces;

public interface IAduanService
{
    Task<CreateAduanResult> CreateAsync(
        Guid pelajarId,
        string? description,
        ImageUploadInput? gambar,
        CancellationToken cancellationToken = default);

    Task<PagedResponse<AduanResponse>> GetByPelajarAsync(
        Guid pelajarId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<AduanResponse?> GetByIdRujukanAsync(
        Guid pelajarId,
        string idRujukan,
        CancellationToken cancellationToken = default);

    Task<AduanImageResult?> OpenGambarAsync(
        Guid pelajarId,
        string idRujukan,
        CancellationToken cancellationToken = default);
}

