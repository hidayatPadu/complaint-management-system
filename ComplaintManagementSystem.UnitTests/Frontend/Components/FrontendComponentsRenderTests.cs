using ComplaintManagementSystem.Frontend.Components;
using ComplaintManagementSystem.Frontend.Interfaces;
using ComplaintManagementSystem.Frontend.Models.Admin;
using ComplaintManagementSystem.Frontend.Models.Aduan;
using ComplaintManagementSystem.Frontend.Models.Auth;
using ComplaintManagementSystem.Frontend.Models.Common;
using ComplaintManagementSystem.Frontend.Pages;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ComplaintManagementSystem.UnitTests.Frontend.Components;

public sealed class FrontendComponentsRenderTests
{
    [Theory]
    [InlineData("Baru", "Baru", "cms-badge-baru")]
    [InlineData("DalamProses", "Dalam Proses", "cms-badge-proses")]
    [InlineData("Selesai", "Selesai", "cms-badge-selesai")]
    [InlineData("Ditolak", "Ditolak", "cms-badge-ditolak")]
    [InlineData("Unknown", "Unknown", "cms-badge-neutral")]
    public async Task StatusBadge_RendersExpectedLabelAndCssClass(string status, string label, string css)
    {
        string html = await RenderAsync<StatusBadge>(new Dictionary<string, object?> { ["Status"] = status });

        Assert.Contains(label, html);
        Assert.Contains(css, html);
    }

    [Fact]
    public async Task ApiAlert_HidesWhenEmpty_AndRendersMessageRetryAfterAndFieldErrors()
    {
        string emptyHtml = await RenderAsync<ApiAlert>();
        Assert.Equal(string.Empty, emptyHtml.Trim());

        Dictionary<string, string[]> errors = new() { ["description"] = ["Wajib diisi."] };
        string populatedHtml = await RenderAsync<ApiAlert>(new Dictionary<string, object?>
        {
            ["Message"] = "Ralat validasi",
            ["RetryAfterSeconds"] = 15,
            ["FieldErrors"] = errors,
            ["Variant"] = "warning"
        });

        Assert.Contains("alert-warning", populatedHtml);
        Assert.Contains("Ralat validasi", populatedHtml);
        Assert.Contains("15 saat", populatedHtml);
        Assert.Contains("description:", populatedHtml);
        Assert.Contains("Wajib diisi.", populatedHtml);
    }

    [Fact]
    public async Task AuthGuard_EnforcesRoleAndRedirectsWhenUnauthenticated()
    {
        FakeAuthState unauth = new(null);
        FakeNavigationManager nav = new();
        await RenderAsync<AuthGuard>(
            new Dictionary<string, object?> { ["RequiredRole"] = UserSession.RoleAdmin },
            services =>
            {
                services.AddSingleton<IAuthStateService>(unauth);
                services.AddSingleton<NavigationManager>(nav);
            });
        Assert.Equal("https://localhost:7174/admin/login", nav.LastNavigatedUri);

        FakeAuthState student = new(CreateStudentSession());
        string deniedHtml = await RenderAsync<AuthGuard>(
            new Dictionary<string, object?> { ["RequiredRole"] = UserSession.RoleAdmin },
            services =>
            {
                services.AddSingleton<IAuthStateService>(student);
                services.AddSingleton<NavigationManager>(new FakeNavigationManager());
            });
        Assert.Contains("Akses Ditolak", deniedHtml);

        RenderFragment child = builder => builder.AddContent(0, "Kandungan Rahsia Admin");
        FakeAuthState admin = new(CreateAdminSession());
        string allowedHtml = await RenderAsync<AuthGuard>(
            new Dictionary<string, object?> { ["RequiredRole"] = UserSession.RoleAdmin, ["ChildContent"] = child },
            services =>
            {
                services.AddSingleton<IAuthStateService>(admin);
                services.AddSingleton<NavigationManager>(new FakeNavigationManager());
            });
        Assert.Contains("Kandungan Rahsia Admin", allowedHtml);
    }

    [Fact]
    public async Task AuthenticatedImage_RendersBlobOnSuccess_AndErrorAlertWhenBlobFails()
    {
        FakeImageBlobInterop blobOk = new("blob:mock-123");
        string okHtml = await RenderAsync<AuthenticatedImage>(
            new Dictionary<string, object?> { ["IdRujukan"] = "ADN-2026-IMG1", ["IsAdmin"] = false },
            services =>
            {
                services.AddSingleton<IStudentAduanApiClient>(new FakeStudentApiClient { ImageResult = ApiResult<ImageBinaryContent>.Success(new ImageBinaryContent([1, 2], "image/png")) });
                services.AddSingleton<IAdminApiClient>(new FakeAdminApiClient());
                services.AddSingleton<IImageBlobInterop>(blobOk);
            });

        Assert.Contains("src=\"blob:mock-123\"", okHtml);
        Assert.Contains("image/png", okHtml);
        Assert.Contains("blob:mock-123", blobOk.RevokedUrls); // dibebaskan semasa DisposeAsync

        FakeImageBlobInterop blobFail = new("");
        string errHtml = await RenderAsync<AuthenticatedImage>(
            new Dictionary<string, object?> { ["IdRujukan"] = "ADN-2026-IMG2", ["IsAdmin"] = false },
            services =>
            {
                services.AddSingleton<IStudentAduanApiClient>(new FakeStudentApiClient { ImageResult = ApiResult<ImageBinaryContent>.Success(new ImageBinaryContent([1, 2], "image/png")) });
                services.AddSingleton<IAdminApiClient>(new FakeAdminApiClient());
                services.AddSingleton<IImageBlobInterop>(blobFail);
            });

        Assert.Contains("Gagal memaparkan gambar", errHtml);
    }

    [Fact]
    public async Task ProtectedPages_DoNotCallApisWhenUnauthenticatedOrWrongRole()
    {
        FakeStudentApiClient studentApi = new();
        FakeAdminApiClient adminApi = new();

        await RenderAsync<StudentAduanList>(
            services: services =>
            {
                services.AddSingleton<IAuthStateService>(new FakeAuthState(null));
                services.AddSingleton<NavigationManager>(new FakeNavigationManager());
                services.AddSingleton<IStudentAduanApiClient>(studentApi);
            });

        await RenderAsync<AdminAduanDetail>(
            new Dictionary<string, object?> { ["IdRujukan"] = "ADN-2026-0001" },
            services =>
            {
                services.AddSingleton<IAuthStateService>(new FakeAuthState(CreateStudentSession()));
                services.AddSingleton<NavigationManager>(new FakeNavigationManager());
                services.AddSingleton<IAdminApiClient>(adminApi);
            });

        await RenderAsync<AdminStudentsList>(
            services: services =>
            {
                services.AddSingleton<IAuthStateService>(new FakeAuthState(null));
                services.AddSingleton<NavigationManager>(new FakeNavigationManager());
                services.AddSingleton<IAdminApiClient>(adminApi);
            });

        Assert.Equal(0, studentApi.CallCount);
        Assert.Equal(0, adminApi.CallCount);
    }

    [Fact]
    public async Task AdminAduanDetail_RendersAllowedTransitionsForBaru_AndTerminalMessageForSelesai()
    {
        DateTime now = new(2026, 12, 27, 4, 0, 0, DateTimeKind.Utc);
        Guid id = Guid.CreateVersion7();

        FakeAdminApiClient baruClient = new()
        {
            AduanDetail = new AdminAduanResponseDto(
                id, "ADN-2026-BARU", id, "24004333", "Hidayat", "Lampu rosak",
                "Baru", null, false, null, now, null, "AAAAAAAAAB8=", null)
        };

        string baruHtml = await RenderAsync<AdminAduanDetail>(
            new Dictionary<string, object?> { ["IdRujukan"] = "ADN-2026-BARU" },
            services =>
            {
                services.AddSingleton<IAuthStateService>(new FakeAuthState(CreateAdminSession()));
                services.AddSingleton<NavigationManager>(new FakeNavigationManager());
                services.AddSingleton<IAdminApiClient>(baruClient);
            });

        Assert.Contains("ADN-2026-BARU", baruHtml);
        Assert.Contains("Hidayat", baruHtml);
        Assert.Contains("value=\"DalamProses\"", baruHtml);
        Assert.Contains("value=\"Ditolak\"", baruHtml);
        Assert.DoesNotContain("value=\"Selesai\"", baruHtml);

        FakeAdminApiClient selesaiClient = new()
        {
            AduanDetail = baruClient.AduanDetail with { IdRujukan = "ADN-2026-DONE", Status = "Selesai" }
        };

        string selesaiHtml = await RenderAsync<AdminAduanDetail>(
            new Dictionary<string, object?> { ["IdRujukan"] = "ADN-2026-DONE" },
            services =>
            {
                services.AddSingleton<IAuthStateService>(new FakeAuthState(CreateAdminSession()));
                services.AddSingleton<NavigationManager>(new FakeNavigationManager());
                services.AddSingleton<IAdminApiClient>(selesaiClient);
            });

        Assert.Contains("status akhir", selesaiHtml);
        Assert.DoesNotContain("Simpan Perubahan Status", selesaiHtml);
    }

    private static async Task<string> RenderAsync<TComponent>(
        IDictionary<string, object?>? parameters = null,
        Action<IServiceCollection>? configureServices = null)
        where TComponent : IComponent
    {
        ServiceCollection services = new();
        configureServices?.Invoke(services);
        await using ServiceProvider provider = services.BuildServiceProvider();
        await using HtmlRenderer renderer = new(provider, NullLoggerFactory.Instance);

        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            ParameterView view = parameters is null ? ParameterView.Empty : ParameterView.FromDictionary(parameters);
            var output = await renderer.RenderComponentAsync<TComponent>(view);
            return output.ToHtmlString();
        });
    }

    private static UserSession CreateStudentSession() =>
        new("s-tok", DateTime.UtcNow.AddHours(1), UserSession.RolePelajar, Guid.NewGuid(), "Hidayat", "h@edu.my", "24004333");

    private static UserSession CreateAdminSession() =>
        new("a-tok", DateTime.UtcNow.AddHours(1), UserSession.RoleAdmin, Guid.NewGuid(), "Admin", "admin@edu.my");

    private sealed class FakeNavigationManager : NavigationManager
    {
        public string? LastNavigatedUri { get; private set; }
        public FakeNavigationManager() => Initialize("https://localhost:7174/", "https://localhost:7174/");
        protected override void NavigateToCore(string uri, bool forceLoad) => LastNavigatedUri = ToAbsoluteUri(uri).ToString();
    }

    private sealed class FakeAuthState(UserSession? session) : IAuthStateService
    {
        public UserSession? CurrentSession => session;
        public bool IsInitialized => true;
        public bool IsAuthenticated => session is not null;
        public bool IsPelajar => session?.Role == UserSession.RolePelajar;
        public bool IsAdmin => session?.Role == UserSession.RoleAdmin;
        public bool SessionExpiredNotice => false;
        public event Action? StateChanged { add { } remove { } }
        public Task InitializeAsync() => Task.CompletedTask;
        public Task SignInStudentAsync(AuthTokenResponseDto<PelajarProfileDto> _) => Task.CompletedTask;
        public Task SignInAdminAsync(AuthTokenResponseDto<AdminProfileDto> _) => Task.CompletedTask;
        public Task SignOutAsync(bool sessionExpired = false) => Task.CompletedTask;
        public void ClearSessionExpiredNotice() { }
    }

    private sealed class FakeImageBlobInterop(string urlToReturn) : IImageBlobInterop
    {
        public List<string> RevokedUrls { get; } = [];
        public Task<string> CreateObjectUrlAsync(byte[] bytes, string contentType) => Task.FromResult(urlToReturn);
        public Task RevokeObjectUrlAsync(string? url)
        {
            if (!string.IsNullOrEmpty(url)) RevokedUrls.Add(url);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeStudentApiClient : IStudentAduanApiClient
    {
        public int CallCount { get; private set; }
        public ApiResult<ImageBinaryContent> ImageResult { get; set; } = ApiResult<ImageBinaryContent>.Failure(System.Net.HttpStatusCode.NotFound, "Tiada");

        public Task<ApiResult<AduanResponseDto>> CreateAsync(string d, byte[]? b, string? n, string? c, string? k, CancellationToken ct = default)
        { CallCount++; return Task.FromResult(ApiResult<AduanResponseDto>.Failure(System.Net.HttpStatusCode.BadRequest, "no")); }

        public Task<ApiResult<PagedResponseDto<AduanResponseDto>>> GetPagedAsync(int p = 1, int s = 20, string? st = null, CancellationToken ct = default)
        { CallCount++; return Task.FromResult(ApiResult<PagedResponseDto<AduanResponseDto>>.Success(new([], p, s, 0))); }

        public Task<ApiResult<CursorPagedResponseDto<AduanResponseDto>>> GetCursorAsync(string? c = null, int s = 20, string? st = null, CancellationToken ct = default)
        { CallCount++; return Task.FromResult(ApiResult<CursorPagedResponseDto<AduanResponseDto>>.Success(new([], s, null, false))); }

        public Task<ApiResult<AduanResponseDto>> GetByIdRujukanAsync(string id, CancellationToken ct = default)
        { CallCount++; return Task.FromResult(ApiResult<AduanResponseDto>.Failure(System.Net.HttpStatusCode.NotFound, "no")); }

        public Task<ApiResult<ImageBinaryContent>> GetGambarAsync(string id, CancellationToken ct = default)
        { CallCount++; return Task.FromResult(ImageResult); }
    }

    private sealed class FakeAdminApiClient : IAdminApiClient
    {
        public int CallCount { get; private set; }
        public AdminAduanResponseDto? AduanDetail { get; set; }

        public Task<ApiResult<PagedResponseDto<AdminAduanResponseDto>>> GetAllAduanPagedAsync(int p = 1, int s = 20, string? st = null, CancellationToken ct = default)
        { CallCount++; return Task.FromResult(ApiResult<PagedResponseDto<AdminAduanResponseDto>>.Success(new([], p, s, 0))); }

        public Task<ApiResult<CursorPagedResponseDto<AdminAduanResponseDto>>> GetAllAduanCursorAsync(string? c = null, int s = 20, string? st = null, CancellationToken ct = default)
        { CallCount++; return Task.FromResult(ApiResult<CursorPagedResponseDto<AdminAduanResponseDto>>.Success(new([], s, null, false))); }

        public Task<ApiResult<AdminAduanResponseDto>> GetAduanByIdRujukanAsync(string id, CancellationToken ct = default)
        {
            CallCount++;
            return Task.FromResult(AduanDetail is not null
                ? ApiResult<AdminAduanResponseDto>.Success(AduanDetail)
                : ApiResult<AdminAduanResponseDto>.Failure(System.Net.HttpStatusCode.NotFound, "no"));
        }

        public Task<ApiResult<ImageBinaryContent>> GetAduanGambarAsync(string id, CancellationToken ct = default)
        { CallCount++; return Task.FromResult(ApiResult<ImageBinaryContent>.Failure(System.Net.HttpStatusCode.NotFound, "no")); }

        public Task<ApiResult<AdminAduanResponseDto>> UpdateAduanStatusAsync(string id, UpdateAduanStatusRequestDto r, CancellationToken ct = default)
        { CallCount++; return Task.FromResult(ApiResult<AdminAduanResponseDto>.Failure(System.Net.HttpStatusCode.BadRequest, "no")); }

        public Task<ApiResult<PagedResponseDto<AdminPelajarResponseDto>>> GetStudentsPagedAsync(int p = 1, int s = 20, CancellationToken ct = default)
        { CallCount++; return Task.FromResult(ApiResult<PagedResponseDto<AdminPelajarResponseDto>>.Success(new([], p, s, 0))); }

        public Task<ApiResult<CursorPagedResponseDto<AdminPelajarResponseDto>>> GetStudentsCursorAsync(string? c = null, int s = 20, CancellationToken ct = default)
        { CallCount++; return Task.FromResult(ApiResult<CursorPagedResponseDto<AdminPelajarResponseDto>>.Success(new([], s, null, false))); }

        public Task<ApiResult<AdminPelajarResponseDto>> UpdateStudentStatusAsync(Guid id, UpdatePelajarStatusRequestDto r, CancellationToken ct = default)
        { CallCount++; return Task.FromResult(ApiResult<AdminPelajarResponseDto>.Failure(System.Net.HttpStatusCode.BadRequest, "no")); }
    }
}

