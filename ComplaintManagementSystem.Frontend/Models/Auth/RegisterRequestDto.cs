namespace ComplaintManagementSystem.Frontend.Models.Auth;

public sealed record RegisterRequestDto(
    string NoMatrik,
    string Email,
    string Nama,
    DateOnly DateOfBirth,
    string Password);

