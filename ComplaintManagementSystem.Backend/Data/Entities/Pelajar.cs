namespace ComplaintManagementSystem.Backend.Data.Entities;

public sealed class Pelajar
{
    public Guid Id { get; set; }

    public string NoMatrik { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string Nama { get; set; } = string.Empty;

    public DateOnly DateOfBirth { get; set; }

    public string PasswordHash { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; }

    public DateTime? UpdatedAtUtc { get; set; }

    public byte[] RowVersion { get; set; } = [];

    public ICollection<AduanPelajar> SenaraiAduan { get; } = [];
}

