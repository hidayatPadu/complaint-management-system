namespace ComplaintManagementSystem.Backend.Models.Admin;

public sealed record AdminPelajarResponse(
    Guid Id,
    string NoMatrik,
    string Email,
    string Nama,
    DateOnly DateOfBirth,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc,
    string RowVersion);

