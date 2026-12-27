using System.Net;
using ComplaintManagementSystem.Frontend.Interfaces;
using ComplaintManagementSystem.Frontend.Models.Auth;
using ComplaintManagementSystem.Frontend.Services;
using Xunit;

namespace ComplaintManagementSystem.UnitTests.Frontend.Services;

public sealed class AuthStateAndBearerHandlerTests
{
    [Fact]
    public async Task AuthStateService_SignInSignOutAndClearNotice_RaiseStateChanged()
    {
        DateTimeOffset now = new(2026, 12, 27, 4, 0, 0, TimeSpan.Zero);
        InMemoryTokenStorage storage = new();
        AuthStateService authState = new(storage, new FixedTimeProvider(now));
        int notifications = 0;
        authState.StateChanged += () => notifications++;

        await authState.SignInStudentAsync(new AuthTokenResponseDto<PelajarProfileDto>(
            "jwt-student-token",
            now.UtcDateTime.AddHours(1),
            new PelajarProfileDto(Guid.NewGuid(), "S20260001", "s1@edu.my", "Siti")));

        Assert.True(authState.IsAuthenticated);
        Assert.True(authState.IsPelajar);
        Assert.False(authState.IsAdmin);
        Assert.NotNull(storage.Session);

        await authState.SignOutAsync(sessionExpired: true);
        Assert.False(authState.IsAuthenticated);
        Assert.True(authState.SessionExpiredNotice);
        Assert.Null(storage.Session);

        authState.ClearSessionExpiredNotice();
        Assert.False(authState.SessionExpiredNotice);
        Assert.Equal(3, notifications);
    }

    [Fact]
    public async Task AuthStateService_ConcurrentInitializeAsync_ReadsStorageOnce()
    {
        InMemoryTokenStorage storage = new() { ReadDelay = TimeSpan.FromMilliseconds(30) };
        AuthStateService authState = new(storage, new FixedTimeProvider(DateTimeOffset.UtcNow));

        await Task.WhenAll(
            authState.InitializeAsync(),
            authState.InitializeAsync(),
            authState.InitializeAsync());

        Assert.Equal(1, storage.GetCallCount);
        Assert.True(authState.IsInitialized);
    }

    [Fact]
    public async Task AuthStateService_WhenStorageThrows_StillMarksInitialized()
    {
        InMemoryTokenStorage storage = new() { ThrowOnGet = true };
        AuthStateService authState = new(storage, new FixedTimeProvider(DateTimeOffset.UtcNow));

        await Assert.ThrowsAsync<InvalidOperationException>(() => authState.InitializeAsync());
        Assert.True(authState.IsInitialized);
    }

    [Fact]
    public async Task BearerTokenHandler_AttachesTokenAndSignsOutOn401()
    {
        DateTimeOffset now = new(2026, 12, 27, 4, 0, 0, TimeSpan.Zero);
        InMemoryTokenStorage storage = new();
        AuthStateService authState = new(storage, new FixedTimeProvider(now));
        await authState.SignInAdminAsync(new AuthTokenResponseDto<AdminProfileDto>(
            "jwt-admin-token",
            now.UtcDateTime.AddHours(1),
            new AdminProfileDto(Guid.NewGuid(), "admin@edu.my", "Admin")));

        string? capturedAuthHeader = null;
        BearerTokenHandler handler = new(authState, new FixedTimeProvider(now))
        {
            InnerHandler = new StubHttpMessageHandler(req =>
            {
                capturedAuthHeader = req.Headers.Authorization?.ToString();
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
            })
        };

        using HttpClient client = new(handler) { BaseAddress = new Uri("https://localhost:7007/") };
        using HttpResponseMessage response = await client.GetAsync("api/admin/aduan");

        Assert.Equal("Bearer jwt-admin-token", capturedAuthHeader);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.False(authState.IsAuthenticated);
        Assert.True(authState.SessionExpiredNotice);
    }

    [Fact]
    public async Task BearerTokenHandler_Anonymous401_DoesNotSetSessionExpiredNotice()
    {
        InMemoryTokenStorage storage = new();
        AuthStateService authState = new(storage, new FixedTimeProvider(DateTimeOffset.UtcNow));
        await authState.InitializeAsync();

        BearerTokenHandler handler = new(authState, new FixedTimeProvider(DateTimeOffset.UtcNow))
        {
            InnerHandler = new StubHttpMessageHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)))
        };

        using HttpClient client = new(handler) { BaseAddress = new Uri("https://localhost:7007/") };
        using HttpResponseMessage response = await client.PostAsync("api/student/login", new StringContent("{}"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.False(authState.SessionExpiredNotice);
    }

    [Fact]
    public async Task BearerTokenHandler_ColdStartUninitialized_InitializesAndAttachesStoredToken()
    {
        DateTimeOffset now = new(2026, 12, 27, 3, 0, 0, TimeSpan.Zero);
        InMemoryTokenStorage storage = new();
        await storage.SetAsync(new UserSession(
            "jwt-stored-student", now.UtcDateTime.AddHours(1), UserSession.RolePelajar,
            Guid.NewGuid(), "Siti", "siti@edu.my", "S20260001"));

        AuthStateService authState = new(storage, new FixedTimeProvider(now));
        Assert.False(authState.IsInitialized);

        string? capturedAuthHeader = null;
        BearerTokenHandler handler = new(authState, new FixedTimeProvider(now))
        {
            InnerHandler = new StubHttpMessageHandler(req =>
            {
                capturedAuthHeader = req.Headers.Authorization?.ToString();
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
            })
        };

        using HttpClient client = new(handler) { BaseAddress = new Uri("https://localhost:7007/") };
        using HttpResponseMessage response = await client.GetAsync("api/student/aduan/cursor");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(authState.IsInitialized);
        Assert.True(authState.IsPelajar);
        Assert.Equal("Bearer jwt-stored-student", capturedAuthHeader);
    }

    [Fact]
    public async Task BearerTokenHandler_ColdStartExpiredStoredToken_ClearsSessionAndOmitsBearerHeader()
    {
        DateTimeOffset now = new(2026, 12, 27, 3, 0, 0, TimeSpan.Zero);
        InMemoryTokenStorage storage = new();
        await storage.SetAsync(new UserSession(
            "jwt-expired", now.UtcDateTime.AddMinutes(-5), UserSession.RolePelajar,
            Guid.NewGuid(), "Siti", "siti@edu.my", "S20260001"));

        AuthStateService authState = new(storage, new FixedTimeProvider(now));

        string? capturedAuthHeader = null;
        BearerTokenHandler handler = new(authState, new FixedTimeProvider(now))
        {
            InnerHandler = new StubHttpMessageHandler(req =>
            {
                capturedAuthHeader = req.Headers.Authorization?.ToString();
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
            })
        };

        using HttpClient client = new(handler) { BaseAddress = new Uri("https://localhost:7007/") };
        using HttpResponseMessage response = await client.GetAsync("api/student/aduan/cursor");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.True(authState.IsInitialized);
        Assert.False(authState.IsAuthenticated);
        Assert.True(authState.SessionExpiredNotice);
        Assert.Null(capturedAuthHeader);
        Assert.Null(storage.Session);
    }

    [Fact]
    public async Task BearerTokenHandler_MidSessionTokenExpires_SignsOutAndOmitsExpiredBearerHeader()
    {
        MutableTimeProvider clock = new(new DateTimeOffset(2026, 12, 27, 15, 0, 0, TimeSpan.Zero));
        InMemoryTokenStorage storage = new();
        AuthStateService authState = new(storage, clock);

        await authState.SignInStudentAsync(new AuthTokenResponseDto<PelajarProfileDto>(
            "jwt-will-expire",
            clock.GetUtcNow().UtcDateTime.AddHours(1),
            new PelajarProfileDto(Guid.NewGuid(), "S20260001", "siti@edu.my", "Siti")));

        clock.Advance(TimeSpan.FromMinutes(61));

        string? capturedAuthHeader = null;
        BearerTokenHandler handler = new(authState, clock)
        {
            InnerHandler = new StubHttpMessageHandler(req =>
            {
                capturedAuthHeader = req.Headers.Authorization?.ToString();
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
            })
        };

        using HttpClient client = new(handler) { BaseAddress = new Uri("https://localhost:7007/") };
        using HttpResponseMessage response = await client.GetAsync("api/student/aduan/cursor");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(capturedAuthHeader);
        Assert.False(authState.IsAuthenticated);
        Assert.True(authState.SessionExpiredNotice);
        Assert.Null(storage.Session);
    }

    private sealed class InMemoryTokenStorage : ITokenStorage
    {
        public UserSession? Session { get; private set; }
        public int GetCallCount { get; private set; }
        public TimeSpan ReadDelay { get; init; }
        public bool ThrowOnGet { get; init; }

        public async Task<UserSession?> GetAsync()
        {
            GetCallCount++;
            if (ReadDelay > TimeSpan.Zero)
            {
                await Task.Delay(ReadDelay);
            }

            if (ThrowOnGet)
            {
                throw new InvalidOperationException("Storage failed");
            }

            return Session;
        }

        public Task SetAsync(UserSession session) { Session = session; return Task.CompletedTask; }
        public Task ClearAsync() { Session = null; return Task.CompletedTask; }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class MutableTimeProvider(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan delta) => _now = _now.Add(delta);
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> handler)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => handler(request);
    }
}
