namespace ComplaintManagementSystem.Frontend.Models.Admin;

public sealed record AdminPelajarResponseDto(
    Guid Id,
    string NoMatrik,
    string Email,
    string Nama,
    DateOnly DateOfBirth,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc,
    string RowVersion);

