namespace ComplaintManagementSystem.Backend.Models.Admin;

public sealed record AdminProfileResponse(
    Guid Id,
    string Email,
    string Nama);

