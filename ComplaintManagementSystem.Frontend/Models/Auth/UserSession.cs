namespace ComplaintManagementSystem.Frontend.Models.Auth;

public sealed record UserSession(
    string AccessToken,
    DateTime ExpiresAtUtc,
    string Role,
    Guid UserId,
    string Nama,
    string Email,
    string? NoMatrik = null)
{
    public const string RolePelajar = "Pelajar";
    public const string RoleAdmin = "Admin";

    public bool IsExpired(DateTime utcNow)
    {
        return string.IsNullOrWhiteSpace(AccessToken) ||
               ExpiresAtUtc.ToUniversalTime() <= utcNow;
    }
}

