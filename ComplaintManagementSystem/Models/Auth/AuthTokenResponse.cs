namespace ComplaintManagementSystem.Models.Auth;

public sealed record AuthTokenResponse<TUser>(
    string AccessToken,
    DateTime ExpiresAtUtc,
    TUser User);

