namespace ComplaintManagementSystem.Backend.Data.Entities;

public sealed class Admin
{
    public Guid Id { get; set; }

    public string Email { get; set; } = string.Empty;

    public string Nama { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; }

    public DateTime? UpdatedAtUtc { get; set; }

    public byte[] RowVersion { get; set; } = [];
}

