namespace ComplaintManagementSystem.Frontend.Models.Auth;

public sealed record LoginRequestDto(
    string Identifier,
    string Password);

