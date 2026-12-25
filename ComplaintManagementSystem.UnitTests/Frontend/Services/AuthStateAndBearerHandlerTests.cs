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

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> handler)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => handler(request);
    }
}

