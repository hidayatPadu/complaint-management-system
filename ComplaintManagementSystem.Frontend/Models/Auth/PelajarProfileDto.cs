namespace ComplaintManagementSystem.Frontend.Models.Auth;

public sealed record PelajarProfileDto(
    Guid Id,
    string NoMatrik,
    string Email,
    string Nama);

