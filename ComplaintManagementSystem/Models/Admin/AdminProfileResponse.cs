namespace ComplaintManagementSystem.Models.Admin;

public sealed record AdminProfileResponse(
    Guid Id,
    string Email,
    string Nama);

