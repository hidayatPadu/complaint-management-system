namespace ComplaintManagementSystem.Frontend.Models.Auth;

public sealed record AdminLoginRequestDto(
    string Email,
    string Password);

