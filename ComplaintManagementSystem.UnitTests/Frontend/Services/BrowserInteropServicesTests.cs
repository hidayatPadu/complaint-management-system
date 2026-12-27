using System.Text.Json;
using ComplaintManagementSystem.Frontend.Models.Auth;
using ComplaintManagementSystem.Frontend.Serialization;
using ComplaintManagementSystem.Frontend.Services;
using Microsoft.JSInterop;
using Xunit;

namespace ComplaintManagementSystem.UnitTests.Frontend.Services;

public sealed class BrowserInteropServicesTests
{
    [Fact]
    public async Task BrowserSessionTokenStorage_SetGetClearAndDispose_WorkCleanly()
    {
        FakeJsModule module = new();
        FakeJsRuntime jsRuntime = new(module);
        await using BrowserSessionTokenStorage storage = new(jsRuntime);

        UserSession session = new("jwt-1", DateTime.UtcNow.AddHours(1), UserSession.RolePelajar, Guid.NewGuid(), "Ali", "ali@edu.my", "S1");
        await storage.SetAsync(session);

        UserSession? loaded = await storage.GetAsync();
        Assert.Equal(session, loaded);

        await storage.ClearAsync();
        Assert.Null(await storage.GetAsync());
    }

    [Fact]
    public async Task BrowserSessionTokenStorage_CorruptJson_AutoClearsAndReturnsNull()
    {
        FakeJsModule module = new();
        module.Store["cms.auth.session.v1"] = "{corrupt-json!!!";
        await using BrowserSessionTokenStorage storage = new(new FakeJsRuntime(module));

        UserSession? result = await storage.GetAsync();

        Assert.Null(result);
        Assert.False(module.Store.ContainsKey("cms.auth.session.v1"));
    }

    [Fact]
    public async Task BrowserSessionTokenStorage_JsExceptions_AreHandledGracefully()
    {
        FakeJsModule module = new() { ThrowOnInvoke = true };
        await using BrowserSessionTokenStorage storage = new(new FakeJsRuntime(module));

        UserSession session = new("jwt", DateTime.UtcNow.AddHours(1), UserSession.RoleAdmin, Guid.NewGuid(), "Admin", "a@edu.my");
        await storage.SetAsync(session);
        Assert.Null(await storage.GetAsync());
        await storage.ClearAsync();

        // Import JS gagal
        await using BrowserSessionTokenStorage failedImport = new(new FakeJsRuntime(module, throwOnImport: true));
        Assert.Null(await failedImport.GetAsync());
        await failedImport.SetAsync(session);
    }

    [Fact]
    public async Task ImageBlobInterop_CreateRevokeAndErrorHandling_WorkCleanly()
    {
        FakeJsModule module = new();
        await using ImageBlobInterop interop = new(new FakeJsRuntime(module));

        string url = await interop.CreateObjectUrlAsync([1, 2, 3], "image/png");
        Assert.Equal("blob:mock-1", url);

        await interop.RevokeObjectUrlAsync(url);
        Assert.Equal(url, Assert.Single(module.RevokedUrls));

        await interop.RevokeObjectUrlAsync(null);
        await interop.RevokeObjectUrlAsync("");
        Assert.Single(module.RevokedUrls);

        module.ThrowOnInvoke = true;
        Assert.Equal(string.Empty, await interop.CreateObjectUrlAsync([1], "image/png"));
        await interop.RevokeObjectUrlAsync("blob:ignored");
    }

    [Fact]
    public void UserSession_DeserializesFromModuleValue()
    {
        UserSession s = new("tok", new DateTime(2026, 12, 27, 8, 0, 0, DateTimeKind.Utc), UserSession.RolePelajar, Guid.NewGuid(), "Siti", "s@edu.my", "S2");
        string json = JsonSerializer.Serialize(s, FrontendJsonContext.Default.UserSession);
        Assert.Equal(s, JsonSerializer.Deserialize(json, FrontendJsonContext.Default.UserSession));
    }

    private sealed class FakeJsRuntime(FakeJsModule module, bool throwOnImport = false) : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
            => InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            if (throwOnImport)
            {
                throw new JSException("import failed");
            }

            return ValueTask.FromResult((TValue)(object)module);
        }
    }

    private sealed class FakeJsModule : IJSObjectReference
    {
        private int _blobSeq;
        public Dictionary<string, string> Store { get; } = [];
        public List<string> RevokedUrls { get; } = [];
        public bool ThrowOnInvoke { get; set; }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
            => InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            if (ThrowOnInvoke)
            {
                throw new JSException("JS call failed");
            }

            switch (identifier)
            {
                case "getSessionItem":
                    string getKey = (string)args![0]!;
                    Store.TryGetValue(getKey, out string? val);
                    return ValueTask.FromResult((TValue)(object)val!);

                case "setSessionItem":
                    Store[(string)args![0]!] = (string)args[1]!;
                    return ValueTask.FromResult(default(TValue)!);

                case "removeSessionItem":
                    Store.Remove((string)args![0]!);
                    return ValueTask.FromResult(default(TValue)!);

                case "createObjectUrl":
                    string url = $"blob:mock-{++_blobSeq}";
                    return ValueTask.FromResult((TValue)(object)url);

                case "revokeObjectUrl":
                    RevokedUrls.Add((string)args![0]!);
                    return ValueTask.FromResult(default(TValue)!);

                default:
                    throw new NotSupportedException(identifier);
            }
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

