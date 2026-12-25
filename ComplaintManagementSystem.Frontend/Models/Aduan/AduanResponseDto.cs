namespace ComplaintManagementSystem.Frontend.Models.Aduan;

public sealed record AduanResponseDto(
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

