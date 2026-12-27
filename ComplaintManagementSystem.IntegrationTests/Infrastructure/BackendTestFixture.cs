using System.Net;
using System.Net.Http.Headers;
using ComplaintManagementSystem.Backend.Configuration;
using ComplaintManagementSystem.Backend.Data;
using ComplaintManagementSystem.Backend.Data.Entities;
using ComplaintManagementSystem.Backend.Endpoints;
using ComplaintManagementSystem.Backend.Extensions;
using ComplaintManagementSystem.Backend.Interfaces;
using ComplaintManagementSystem.Frontend.Interfaces;
using ComplaintManagementSystem.Frontend.Models.Auth;
using ComplaintManagementSystem.Frontend.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xunit;

namespace ComplaintManagementSystem.IntegrationTests.Infrastructure;

[CollectionDefinition("BackendSql")]
public sealed class BackendSqlCollection : ICollectionFixture<BackendTestFixture>;

public sealed class BackendTestFixture : IAsyncLifetime
{
    public const string AllowedOrigin = "https://localhost:7174";
    public const string DisallowedOrigin = "https://evil.example.com";
    public const string ClientIpHeader = "X-Test-Client-Ip";
    public const string SeedPassword = "IntTest!Password2026";
    public const string Admin1Email = "admin1.inttest@cms.edu.my";
    public const string Admin2Email = "admin2.inttest@cms.edu.my";
    public const string InactiveAdminEmail = "admin.inactive@cms.edu.my";
    public const string Student1NoMatrik = "INT20260001";
    public const string Student1Email = "student1.inttest@cms.edu.my";
    public const string Student2NoMatrik = "INT20260002";
    public const string Student2Email = "student2.inttest@cms.edu.my";
    public const string InactiveStudentNoMatrik = "INT20260099";
    public const string InactiveStudentEmail = "inactive.inttest@cms.edu.my";

    // PNG 1x1 sah lengkap (Signature + IHDR + IDAT + IEND)
    public static readonly byte[] ValidPngBytes = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    public static readonly byte[] ValidMinimalJpegBytes =
    [
        0xFF, 0xD8,
        0xFF, 0xC0, 0x00, 0x0B, 0x08, 0x00, 0x01, 0x00, 0x01, 0x01, 0x01, 0x11, 0x00,
        0xFF, 0xDA, 0x00, 0x08, 0x01, 0x01, 0x00, 0x00, 0x3F, 0x00,
        0x7F, 0x00,
        0xFF, 0xD9
    ];

    public static readonly byte[] ValidWebpVp8lBytes =
    [
        (byte)'R', (byte)'I', (byte)'F', (byte)'F', 0x12, 0x00, 0x00, 0x00,
        (byte)'W', (byte)'E', (byte)'B', (byte)'P',
        (byte)'V', (byte)'P', (byte)'8', (byte)'L', 0x06, 0x00, 0x00, 0x00,
        0x2F, 0x00, 0x00, 0x00, 0x00, 0x00
    ];

    public static readonly byte[] TruncatedPngBytes =
        [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x01, 0x02, 0x03];

    public const string JwtSecret =
        "integration-test-only-hmac-sha256-secret-key-minimum-64-characters-0123456789";

    private readonly string _masterConnectionString;
    private readonly string _tempDatabaseName;
    private readonly string _tempStorageDir;
    private int _ipSequence;
    private WebApplication? _app;

    public BackendTestFixture()
    {
        _masterConnectionString = Environment.GetEnvironmentVariable("TEST_SQL_MASTER_CONNECTION")
            ?? "Server=localhost;Database=master;Trusted_Connection=True;TrustServerCertificate=True;";

        _tempDatabaseName = $"ComplaintManagementDb_IntTest_{Guid.NewGuid():N}"[..40];

        SqlConnectionStringBuilder builder = new(_masterConnectionString)
        {
            InitialCatalog = _tempDatabaseName
        };
        TempConnectionString = builder.ConnectionString;

        _tempStorageDir = Path.Combine(Path.GetTempPath(), $"cms-inttest-storage-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempStorageDir);
    }

    public string TempConnectionString { get; }
    public string StorageDir => _tempStorageDir;
    public Guid Admin1Id { get; private set; }
    public Guid Admin2Id { get; private set; }
    public Guid InactiveAdminId { get; private set; }
    public Guid Student1Id { get; private set; }
    public Guid Student2Id { get; private set; }
    public Guid InactiveStudentId { get; private set; }
    public IServiceProvider Services => _app?.Services ?? throw new InvalidOperationException("Host belum dimulakan.");

    public string NextClientIp()
    {
        int seq = Interlocked.Increment(ref _ipSequence);
        int octet3 = (seq / 250) % 250;
        int octet4 = (seq % 250) + 1;
        return $"10.99.{octet3}.{octet4}";
    }

    public IServiceScope CreateDbScope() => Services.CreateScope();

    public HttpClient CreateRawClient(string? clientIp = null)
    {
        HttpClient client = _app!.GetTestClient();
        client.BaseAddress = new Uri("https://localhost/");
        if (!string.IsNullOrWhiteSpace(clientIp))
        {
            client.DefaultRequestHeaders.TryAddWithoutValidation(ClientIpHeader, clientIp);
        }

        return client;
    }

    public string IssueToken(Guid userId, string nama, string role)
    {
        IJwtTokenService jwtService = Services.GetRequiredService<IJwtTokenService>();
        return jwtService.GenerateToken(userId, nama, role).Token;
    }

    public HttpClient CreateAuthorizedRawClient(Guid userId, string nama, string role, string? clientIp = null)
    {
        HttpClient client = CreateRawClient(clientIp ?? NextClientIp());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", IssueToken(userId, nama, role));
        return client;
    }

    public FrontendClientBundle CreateFrontendClientBundle(string? clientIp = null)
    {
        InMemoryTokenStorage tokenStorage = new();
        AuthStateService authState = new(tokenStorage, TimeProvider.System);
        BearerTokenHandler bearerHandler = new(authState, TimeProvider.System)
        {
            InnerHandler = _app!.GetTestServer().CreateHandler()
        };

        HttpClient httpClient = new(bearerHandler)
        {
            BaseAddress = new Uri("https://localhost/")
        };
        httpClient.DefaultRequestHeaders.TryAddWithoutValidation(ClientIpHeader, clientIp ?? NextClientIp());

        return new FrontendClientBundle(
            HttpClient: httpClient,
            AuthState: authState,
            Health: new HealthApiClient(httpClient),
            Auth: new AuthApiClient(httpClient),
            StudentAduan: new StudentAduanApiClient(httpClient),
            Admin: new AdminApiClient(httpClient));
    }

    public async Task InitializeAsync()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Development
        });

        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Logging.SetMinimumLevel(LogLevel.Warning);

        Dictionary<string, string?> config = new()
        {
            ["ConnectionStrings:DefaultConnection"] = TempConnectionString,
            ["Jwt:SecretKey"] = JwtSecret,
            ["Jwt:Issuer"] = "ComplaintManagementSystem",
            ["Jwt:Audience"] = "ComplaintManagementSystemUsers",
            ["Jwt:ExpireMinutes"] = "60",
            ["FileStorage:RootPath"] = _tempStorageDir,
            ["FileStorage:MaxFileSizeBytes"] = "5242880",
            ["FileStorage:MaxConcurrentOperations"] = "8",
            ["FileStorage:ConcurrencyAcquireTimeoutMs"] = "5000",
            ["ReverseProxy:Enabled"] = "false",
            ["Cors:AllowedOrigins:0"] = AllowedOrigin
        };

        builder.Configuration.AddInMemoryCollection(config);
        builder.Services.AddApplicationServices(builder.Configuration);

        _app = builder.Build();
        _app.UseExceptionHandler();
        _app.UseCors(AppPolicies.FrontendCors);

        _app.Use(static (context, next) =>
        {
            PathString path = context.Request.Path;
            if (path.StartsWithSegments("/api/student/login", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWithSegments("/api/student/register", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWithSegments("/api/admin/login", StringComparison.OrdinalIgnoreCase))
            {
                context.Request.Headers.Remove("Accept-Encoding");
            }

            return next(context);
        });

        _app.UseResponseCompression();

        _app.Use(static (context, next) =>
        {
            if (context.Request.Headers.TryGetValue(ClientIpHeader, out var values) &&
                IPAddress.TryParse(values.ToString(), out IPAddress? ip))
            {
                context.Connection.RemoteIpAddress = ip;
            }

            return next(context);
        });

        _app.UseAuthentication();
        _app.UseRateLimiter();
        _app.UseAuthorization();

        _app.MapAuthEndpoints();
        _app.MapAdminEndpoints();
        _app.MapHealthEndpoints();
        _app.MapAduanEndpoints();

        await _app.StartAsync();

        using IServiceScope scope = _app.Services.CreateScope();
        AppDbContext dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.MigrateAsync();

        bool rcsiEnabled = await IsRcsiEnabledAsync();
        if (!rcsiEnabled)
        {
            throw new InvalidOperationException("RCSI mesti aktif selepas migrasi.");
        }

        await SeedUsersAsync(dbContext);
    }

    public async Task DisposeAsync()
    {
        if (_app is not null)
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
        }

        SqlConnection.ClearAllPools();
        await DropTempDatabaseAsync();

        if (Directory.Exists(_tempStorageDir))
        {
            Directory.Delete(_tempStorageDir, recursive: true);
        }
    }

    private async Task SeedUsersAsync(AppDbContext dbContext)
    {
        DateTimeOffset now = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        PasswordHasher<Admin> adminHasher = new();
        PasswordHasher<Pelajar> pelajarHasher = new();

        Admin admin1 = new()
        {
            Id = Guid.CreateVersion7(now),
            Email = Admin1Email,
            Nama = "Admin Satu",
            IsActive = true,
            CreatedAtUtc = now.UtcDateTime
        };
        admin1.PasswordHash = adminHasher.HashPassword(admin1, SeedPassword);

        Admin admin2 = new()
        {
            Id = Guid.CreateVersion7(now.AddSeconds(30)),
            Email = Admin2Email,
            Nama = "Admin Dua",
            IsActive = true,
            CreatedAtUtc = now.AddSeconds(30).UtcDateTime
        };
        admin2.PasswordHash = adminHasher.HashPassword(admin2, SeedPassword);

        Admin inactiveAdmin = new()
        {
            Id = Guid.CreateVersion7(now.AddSeconds(45)),
            Email = InactiveAdminEmail,
            Nama = "Admin Nyahaktif",
            IsActive = false,
            CreatedAtUtc = now.AddSeconds(45).UtcDateTime
        };
        inactiveAdmin.PasswordHash = adminHasher.HashPassword(inactiveAdmin, SeedPassword);

        Pelajar student1 = new()
        {
            Id = Guid.CreateVersion7(now.AddMinutes(1)),
            NoMatrik = Student1NoMatrik,
            Email = Student1Email,
            Nama = "Pelajar Integrasi Satu",
            DateOfBirth = new DateOnly(2004, 5, 14),
            IsActive = true,
            CreatedAtUtc = now.AddMinutes(1).UtcDateTime
        };
        student1.PasswordHash = pelajarHasher.HashPassword(student1, SeedPassword);

        Pelajar student2 = new()
        {
            Id = Guid.CreateVersion7(now.AddMinutes(2)),
            NoMatrik = Student2NoMatrik,
            Email = Student2Email,
            Nama = "Pelajar Integrasi Dua",
            DateOfBirth = new DateOnly(2003, 8, 22),
            IsActive = true,
            CreatedAtUtc = now.AddMinutes(2).UtcDateTime
        };
        student2.PasswordHash = pelajarHasher.HashPassword(student2, SeedPassword);

        Pelajar inactiveStudent = new()
        {
            Id = Guid.CreateVersion7(now.AddMinutes(3)),
            NoMatrik = InactiveStudentNoMatrik,
            Email = InactiveStudentEmail,
            Nama = "Pelajar Tidak Aktif",
            DateOfBirth = new DateOnly(2004, 2, 11),
            IsActive = false,
            CreatedAtUtc = now.AddMinutes(3).UtcDateTime
        };
        inactiveStudent.PasswordHash = pelajarHasher.HashPassword(inactiveStudent, SeedPassword);

        dbContext.Admin.AddRange(admin1, admin2, inactiveAdmin);
        dbContext.Pelajar.AddRange(student1, student2, inactiveStudent);
        await dbContext.SaveChangesAsync();

        Admin1Id = admin1.Id;
        Admin2Id = admin2.Id;
        InactiveAdminId = inactiveAdmin.Id;
        Student1Id = student1.Id;
        Student2Id = student2.Id;
        InactiveStudentId = inactiveStudent.Id;
    }

    private async Task<bool> IsRcsiEnabledAsync()
    {
        await using SqlConnection connection = new(_masterConnectionString);
        await connection.OpenAsync();
        await using SqlCommand cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT is_read_committed_snapshot_on FROM sys.databases WHERE name = @dbName";
        cmd.Parameters.AddWithValue("@dbName", _tempDatabaseName);
        object? result = await cmd.ExecuteScalarAsync();
        return result is bool flag && flag;
    }

    private async Task DropTempDatabaseAsync()
    {
        await using SqlConnection connection = new(_masterConnectionString);
        await connection.OpenAsync();
        await using SqlCommand cmd = connection.CreateCommand();
        cmd.CommandText = $"""
            IF DB_ID(N'{_tempDatabaseName}') IS NOT NULL
            BEGIN
                ALTER DATABASE [{_tempDatabaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                DROP DATABASE [{_tempDatabaseName}];
            END
            """;
        await cmd.ExecuteNonQueryAsync();
    }

    private sealed class InMemoryTokenStorage : ITokenStorage
    {
        private UserSession? _session;
        public Task<UserSession?> GetAsync() => Task.FromResult(_session);
        public Task SetAsync(UserSession session) { _session = session; return Task.CompletedTask; }
        public Task ClearAsync() { _session = null; return Task.CompletedTask; }
    }
}

public sealed record FrontendClientBundle(
    HttpClient HttpClient,
    IAuthStateService AuthState,
    IHealthApiClient Health,
    IAuthApiClient Auth,
    IStudentAduanApiClient StudentAduan,
    IAdminApiClient Admin) : IDisposable
{
    public void Dispose()
    {
        HttpClient.Dispose();
    }
}
