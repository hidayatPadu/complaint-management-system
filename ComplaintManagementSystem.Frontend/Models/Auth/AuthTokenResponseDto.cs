namespace ComplaintManagementSystem.Frontend.Models.Auth;

public sealed record AuthTokenResponseDto<TUser>(
    string AccessToken,
    DateTime ExpiresAtUtc,
    TUser User);

