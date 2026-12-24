namespace ComplaintManagementSystem.Backend.Models.Admin;

public sealed record AdminAduanResponse(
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
