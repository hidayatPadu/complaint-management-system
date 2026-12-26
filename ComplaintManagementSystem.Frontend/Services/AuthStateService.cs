using ComplaintManagementSystem.Frontend.Interfaces;
using ComplaintManagementSystem.Frontend.Models.Auth;

namespace ComplaintManagementSystem.Frontend.Services;

public sealed class AuthStateService : IAuthStateService
{
    private readonly ITokenStorage _tokenStorage;
    private readonly TimeProvider _timeProvider;
    private Task? _initializationTask;

    public AuthStateService(ITokenStorage tokenStorage, TimeProvider timeProvider)
    {
        _tokenStorage = tokenStorage;
        _timeProvider = timeProvider;
    }

    public UserSession? CurrentSession { get; private set; }
    public bool IsInitialized { get; private set; }
    public bool SessionExpiredNotice { get; private set; }

    public bool IsAuthenticated =>
        CurrentSession is not null &&
        !CurrentSession.IsExpired(_timeProvider.GetUtcNow().UtcDateTime);

    public bool IsPelajar =>
        IsAuthenticated &&
        string.Equals(CurrentSession!.Role, UserSession.RolePelajar, StringComparison.Ordinal);

    public bool IsAdmin =>
        IsAuthenticated &&
        string.Equals(CurrentSession!.Role, UserSession.RoleAdmin, StringComparison.Ordinal);

    public event Action? StateChanged;

    public Task InitializeAsync()
    {
        if (IsInitialized)
        {
            return Task.CompletedTask;
        }

        _initializationTask ??= InitializeCoreAsync();
        return _initializationTask;
    }

    public async Task SignInStudentAsync(AuthTokenResponseDto<PelajarProfileDto> authResponse)
    {
        UserSession session = new(
            AccessToken: authResponse.AccessToken,
            ExpiresAtUtc: authResponse.ExpiresAtUtc,
            Role: UserSession.RolePelajar,
            UserId: authResponse.User.Id,
            Nama: authResponse.User.Nama,
            Email: authResponse.User.Email,
            NoMatrik: authResponse.User.NoMatrik);

        CurrentSession = session;
        IsInitialized = true;
        SessionExpiredNotice = false;
        await _tokenStorage.SetAsync(session);
        NotifyStateChanged();
    }

    public async Task SignInAdminAsync(AuthTokenResponseDto<AdminProfileDto> authResponse)
    {
        UserSession session = new(
            AccessToken: authResponse.AccessToken,
            ExpiresAtUtc: authResponse.ExpiresAtUtc,
            Role: UserSession.RoleAdmin,
            UserId: authResponse.User.Id,
            Nama: authResponse.User.Nama,
            Email: authResponse.User.Email);

        CurrentSession = session;
        IsInitialized = true;
        SessionExpiredNotice = false;
        await _tokenStorage.SetAsync(session);
        NotifyStateChanged();
    }

    public async Task SignOutAsync(bool sessionExpired = false)
    {
        CurrentSession = null;
        IsInitialized = true;
        SessionExpiredNotice = sessionExpired;
        await _tokenStorage.ClearAsync();
        NotifyStateChanged();
    }

    public void ClearSessionExpiredNotice()
    {
        if (!SessionExpiredNotice)
        {
            return;
        }

        SessionExpiredNotice = false;
        NotifyStateChanged();
    }

    private async Task InitializeCoreAsync()
    {
        try
        {
            UserSession? stored = await _tokenStorage.GetAsync();
            DateTime nowUtc = _timeProvider.GetUtcNow().UtcDateTime;

            if (stored is not null && !stored.IsExpired(nowUtc))
            {
                CurrentSession = stored;
            }
            else if (stored is not null)
            {
                await _tokenStorage.ClearAsync();
                SessionExpiredNotice = true;
            }
        }
        finally
        {
            IsInitialized = true;
            NotifyStateChanged();
        }
    }

    private void NotifyStateChanged()
    {
        StateChanged?.Invoke();
    }
}

