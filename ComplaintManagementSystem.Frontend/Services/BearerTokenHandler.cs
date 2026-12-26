using System.Net;
using System.Net.Http.Headers;
using ComplaintManagementSystem.Frontend.Interfaces;
using ComplaintManagementSystem.Frontend.Models.Auth;

namespace ComplaintManagementSystem.Frontend.Services;

public sealed class BearerTokenHandler : DelegatingHandler
{
    private readonly IAuthStateService _authStateService;
    private readonly TimeProvider _timeProvider;

    public BearerTokenHandler(IAuthStateService authStateService, TimeProvider timeProvider)
    {
        _authStateService = authStateService;
        _timeProvider = timeProvider;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        if (!_authStateService.IsInitialized)
        {
            await _authStateService.InitializeAsync();
        }

        bool attachedBearer = false;

        if (request.Headers.Authorization is null)
        {
            UserSession? session = _authStateService.CurrentSession;
            if (session is not null)
            {
                if (!session.IsExpired(_timeProvider.GetUtcNow().UtcDateTime))
                {
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
                    attachedBearer = true;
                }
                else
                {
                    await _authStateService.SignOutAsync(sessionExpired: true);
                }
            }
        }

        HttpResponseMessage response = await base.SendAsync(request, cancellationToken);

        if (attachedBearer && response.StatusCode == HttpStatusCode.Unauthorized)
        {
            await _authStateService.SignOutAsync(sessionExpired: true);
        }

        return response;
    }
}

