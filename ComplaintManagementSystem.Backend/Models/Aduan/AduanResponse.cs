namespace ComplaintManagementSystem.Backend.Models.Aduan;

public sealed record AduanResponse(
    Guid Id,
    string IdRujukan,
    Guid PelajarId,
    string Description,
    string Status,
    string? CatatanAdmin,
    bool AdaGambar,
    string? GambarUrl,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);
