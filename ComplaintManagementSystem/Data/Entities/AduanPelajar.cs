namespace ComplaintManagementSystem.Data.Entities;

public sealed class AduanPelajar
{
    public Guid Id { get; set; }

    public string IdRujukan { get; set; } = string.Empty;

    public Guid PelajarId { get; set; }

    public string Description { get; set; } = string.Empty;

    public string? GambarPath { get; set; }

    public string? GambarContentType { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime? UpdatedAtUtc { get; set; }

    public byte[] RowVersion { get; set; } = [];
}

