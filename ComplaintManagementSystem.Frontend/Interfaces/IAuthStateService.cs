using ComplaintManagementSystem.Frontend.Models.Auth;

namespace ComplaintManagementSystem.Frontend.Interfaces;

public interface IAuthStateService
{
    UserSession? CurrentSession { get; }
    bool IsInitialized { get; }
    bool IsAuthenticated { get; }
    bool IsPelajar { get; }
    bool IsAdmin { get; }
    bool SessionExpiredNotice { get; }

    event Action? StateChanged;

    Task InitializeAsync();
    Task SignInStudentAsync(AuthTokenResponseDto<PelajarProfileDto> authResponse);
    Task SignInAdminAsync(AuthTokenResponseDto<AdminProfileDto> authResponse);
    Task SignOutAsync(bool sessionExpired = false);
    void ClearSessionExpiredNotice();
}

