namespace ComplaintManagementSystem.Frontend.Models.Aduan;

public sealed record AdminAduanResponseDto(
    Guid Id,
    string IdRujukan,
    Guid PelajarId,
    string PelajarNoMatrik,
    string PelajarNama,
    string Description,
    string Status,
    string? CatatanAdmin,
    bool AdaGambar,
    string? GambarUrl,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc,
    string RowVersion,
    Guid? UpdatedByAdminId);

