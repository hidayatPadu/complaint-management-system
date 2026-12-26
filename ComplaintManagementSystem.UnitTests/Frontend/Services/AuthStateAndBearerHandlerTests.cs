using System.Net;
using ComplaintManagementSystem.Frontend.Interfaces;
using ComplaintManagementSystem.Frontend.Models.Auth;
using ComplaintManagementSystem.Frontend.Services;
using Xunit;

namespace ComplaintManagementSystem.UnitTests.Frontend.Services;

public sealed class AuthStateAndBearerHandlerTests
{
    [Fact]
    public async Task AuthStateService_SignInAndSignOut_UpdateStorageAndRoleFlags()
    {
        DateTimeOffset now = new(2026, 12, 25, 4, 0, 0, TimeSpan.Zero);
        InMemoryTokenStorage storage = new();
        AuthStateService authState = new(storage, new FixedTimeProvider(now));

        AuthTokenResponseDto<PelajarProfileDto> response = new(
            "jwt-student-token",
            now.UtcDateTime.AddHours(1),
            new PelajarProfileDto(Guid.NewGuid(), "S20260001", "s1@edu.my", "Siti"));

        await authState.SignInStudentAsync(response);

        Assert.True(authState.IsAuthenticated);
        Assert.True(authState.IsPelajar);
        Assert.False(authState.IsAdmin);
        Assert.NotNull(storage.Session);

        await authState.SignOutAsync();

        Assert.False(authState.IsAuthenticated);
        Assert.Null(storage.Session);
    }

    [Fact]
    public async Task BearerTokenHandler_AttachesTokenAndSignsOutOn401()
    {
        DateTimeOffset now = new(2026, 12, 25, 4, 0, 0, TimeSpan.Zero);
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
    public async Task BearerTokenHandler_ColdStartUninitialized_InitializesAndAttachesStoredToken()
    {
        DateTimeOffset now = new(2026, 12, 26, 3, 0, 0, TimeSpan.Zero);
        InMemoryTokenStorage storage = new();
        await storage.SetAsync(new UserSession(
            AccessToken: "jwt-stored-student",
            ExpiresAtUtc: now.UtcDateTime.AddHours(1),
            Role: UserSession.RolePelajar,
            UserId: Guid.NewGuid(),
            Nama: "Siti",
            Email: "siti@edu.my",
            NoMatrik: "S20260001"));

        // Sengaja cipta AuthStateService baharu tanpa memanggil InitializeAsync() (simulasi refresh F5).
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
        DateTimeOffset now = new(2026, 12, 26, 3, 0, 0, TimeSpan.Zero);
        InMemoryTokenStorage storage = new();
        await storage.SetAsync(new UserSession(
            AccessToken: "jwt-expired",
            ExpiresAtUtc: now.UtcDateTime.AddMinutes(-5),
            Role: UserSession.RolePelajar,
            UserId: Guid.NewGuid(),
            Nama: "Siti",
            Email: "siti@edu.my",
            NoMatrik: "S20260001"));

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
        MutableTimeProvider clock = new(new DateTimeOffset(2026, 12, 26, 15, 0, 0, TimeSpan.Zero));
        InMemoryTokenStorage storage = new();
        AuthStateService authState = new(storage, clock);

        await authState.SignInStudentAsync(new AuthTokenResponseDto<PelajarProfileDto>(
            "jwt-will-expire",
            clock.GetUtcNow().UtcDateTime.AddHours(1),
            new PelajarProfileDto(Guid.NewGuid(), "S20260001", "siti@edu.my", "Siti")));

        Assert.True(authState.IsAuthenticated);

        // Gerakkan masa 61 minit ke hadapan (token luput di tengah sesi).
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
        public Task<UserSession?> GetAsync() => Task.FromResult(Session);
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

