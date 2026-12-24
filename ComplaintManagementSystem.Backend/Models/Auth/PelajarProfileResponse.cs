namespace ComplaintManagementSystem.Backend.Models.Auth;

public sealed record PelajarProfileResponse(
    Guid Id,
    string NoMatrik,
    string Email,
    string Nama);

