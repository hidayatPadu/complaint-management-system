using ComplaintManagementSystem.Frontend.Models.Auth;

namespace ComplaintManagementSystem.Frontend.Interfaces;

public interface ITokenStorage
{
    Task<UserSession?> GetAsync();
    Task SetAsync(UserSession session);
    Task ClearAsync();
}

