using ComplaintManagementSystem.Frontend.Interfaces;
using Microsoft.JSInterop;

namespace ComplaintManagementSystem.Frontend.Services;

public sealed class ImageBlobInterop : IImageBlobInterop, IAsyncDisposable
{
    private readonly IJSRuntime _jsRuntime;
    private IJSObjectReference? _module;

    public ImageBlobInterop(IJSRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime;
    }

    public async Task<string> CreateObjectUrlAsync(byte[] bytes, string contentType)
    {
        try
        {
            IJSObjectReference? module = await GetModuleAsync();
            if (module is null)
            {
                return string.Empty;
            }

            return await module.InvokeAsync<string>("createObjectUrl", bytes, contentType);
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException or InvalidOperationException)
        {
            return string.Empty;
        }
    }

    public async Task RevokeObjectUrlAsync(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || _module is null)
        {
            return;
        }

        try
        {
            await _module.InvokeVoidAsync("revokeObjectUrl", url);
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException or InvalidOperationException)
        {
            // Abaikan jika halaman sudah ditutup.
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
                // Abaikan jika halaman sudah ditutup.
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
