namespace ComplaintManagementSystem.Backend.Data.Entities;

public sealed class AduanPelajar
{
    public Guid Id { get; set; }

    public string IdRujukan { get; set; } = string.Empty;

    public Guid PelajarId { get; set; }

    public string Description { get; set; } = string.Empty;

    public StatusAduan Status { get; set; } = StatusAduan.Baru;

    public string? CatatanAdmin { get; set; }

    public string? GambarPath { get; set; }

    public string? GambarContentType { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime? UpdatedAtUtc { get; set; }

    public Guid? UpdatedByAdminId { get; set; }

    public byte[] RowVersion { get; set; } = [];

    public Pelajar Pelajar { get; set; } = null!;

    public Admin? UpdatedByAdmin { get; set; }
}
