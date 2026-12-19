namespace ComplaintManagementSystem.Models;

public sealed record AduanResponse(
    Guid Id,
    string IdRujukan,
    Guid PelajarId,
    string Description,
    bool AdaGambar,
    string? GambarUrl,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);

