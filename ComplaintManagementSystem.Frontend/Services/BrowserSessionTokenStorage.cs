using System.Text.Json;
using ComplaintManagementSystem.Frontend.Interfaces;
using ComplaintManagementSystem.Frontend.Models.Auth;
using ComplaintManagementSystem.Frontend.Serialization;
using Microsoft.JSInterop;

namespace ComplaintManagementSystem.Frontend.Services;

public sealed class BrowserSessionTokenStorage : ITokenStorage, IAsyncDisposable
{
    private const string StorageKey = "cms.auth.session.v1";

    private readonly IJSRuntime _jsRuntime;
    private IJSObjectReference? _module;

    public BrowserSessionTokenStorage(IJSRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime;
    }

    public async Task<UserSession?> GetAsync()
    {
        string? rawJson;
        try
        {
            IJSObjectReference? module = await GetModuleAsync();
            if (module is null)
            {
                return null;
            }

            rawJson = await module.InvokeAsync<string?>("getSessionItem", StorageKey);
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException or InvalidOperationException)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(rawJson, FrontendJsonContext.Default.UserSession);
        }
        catch (JsonException)
        {
            await ClearAsync();
            return null;
        }
    }

    public async Task SetAsync(UserSession session)
    {
        try
        {
            IJSObjectReference? module = await GetModuleAsync();
            if (module is null)
            {
                return;
            }

            string json = JsonSerializer.Serialize(session, FrontendJsonContext.Default.UserSession);
            await module.InvokeVoidAsync("setSessionItem", StorageKey, json);
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException or InvalidOperationException)
        {
            // Storan sesi pelayar mungkin tidak tersedia dalam mod privasi ketat.
        }
    }

    public async Task ClearAsync()
    {
        try
        {
            IJSObjectReference? module = await GetModuleAsync();
            if (module is null)
            {
                return;
            }

            await module.InvokeVoidAsync("removeSessionItem", StorageKey);
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException or InvalidOperationException)
        {
            // Abaikan jika storan sesi tidak tersedia atau halaman sudah ditutup.
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            try
            {
                await _module.DisposeAsync();
            }
            catch (Exception exception) when (exception is JSException or JSDisconnectedException)
            {
                // Litar/halaman sudah ditutup.
            }
        }
    }

    private async Task<IJSObjectReference?> GetModuleAsync()
    {
        if (_module is not null)
        {
            return _module;
        }

        try
        {
            _module = await _jsRuntime.InvokeAsync<IJSObjectReference>("import", "./js/appInterop.js");
            return _module;
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException or InvalidOperationException)
        {
            return null;
        }
    }
}
