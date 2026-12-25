using ComplaintManagementSystem.Backend.Configuration;
using ComplaintManagementSystem.Backend.Models.Aduan;
using ComplaintManagementSystem.Backend.Models.Common;
using ComplaintManagementSystem.Backend.Services;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace ComplaintManagementSystem.UnitTests.Backend.Services;

public sealed class LocalFileStorageServiceTests : IDisposable
{
    private static readonly byte[] ValidPngBytes = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    private static readonly byte[] TruncatedPngBytes =
        [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x01, 0x02, 0x03];

    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"cms-storeunit-{Guid.NewGuid():N}");

    public LocalFileStorageServiceTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task SaveAndOpenRead_ValidPng_RoundTripsAndDeletes()
    {
        using LocalFileStorageService service = CreateService(maxConcurrentWrites: 2);

        ServiceResult<StoredImage> saved;
        await using (MemoryStream input = new(ValidPngBytes))
        {
            saved = await service.SaveImageAsync(input, ValidPngBytes.Length);
        }

        Assert.True(saved.IsSuccess);
        Assert.Equal("image/png", saved.Value!.ContentType);

        ServiceResult<Stream> opened = await service.OpenReadAsync(saved.Value.StorageKey);
        Assert.True(opened.IsSuccess);

        await using (Stream stream = opened.Value!)
        using (MemoryStream copy = new())
        {
            await stream.CopyToAsync(copy);
            Assert.Equal(ValidPngBytes, copy.ToArray());
        }

        await service.DeleteAsync(saved.Value.StorageKey);
        ServiceResult<Stream> missing = await service.OpenReadAsync(saved.Value.StorageKey);
        Assert.False(missing.IsSuccess);
        Assert.Equal(ResultErrorType.NotFound, missing.ErrorType);
    }

    [Fact]
    public async Task OpenReadAsync_ManyOpenStreams_DoNotStarveSaveImageAsync()
    {
        using LocalFileStorageService service = CreateService(maxConcurrentWrites: 2);

        ServiceResult<StoredImage> seed;
        await using (MemoryStream input = new(ValidPngBytes))
        {
            seed = await service.SaveImageAsync(input, ValidPngBytes.Length);
        }

        Assert.True(seed.IsSuccess);

        List<Stream> openStreams = [];
        try
        {
            for (int i = 0; i < 10; i++)
            {
                ServiceResult<Stream> readResult = await service.OpenReadAsync(seed.Value!.StorageKey);
                Assert.True(readResult.IsSuccess);
                openStreams.Add(readResult.Value!);
            }

            await using MemoryStream upload = new(ValidPngBytes);
            ServiceResult<StoredImage> uploadedWhileReading = await service.SaveImageAsync(upload, ValidPngBytes.Length);
            Assert.True(uploadedWhileReading.IsSuccess);
            await service.DeleteAsync(uploadedWhileReading.Value!.StorageKey);
        }
        finally
        {
            foreach (Stream stream in openStreams)
            {
                await stream.DisposeAsync();
            }
        }
    }

    [Fact]
    public async Task SaveImageAsync_RepeatedInvalidImages_DoNotLeakWriteSemaphorePermits()
    {
        using LocalFileStorageService service = CreateService(maxConcurrentWrites: 2);

        for (int i = 0; i < 10; i++)
        {
            await using MemoryStream bad = new(TruncatedPngBytes);
            ServiceResult<StoredImage> result = await service.SaveImageAsync(bad, TruncatedPngBytes.Length);
            Assert.False(result.IsSuccess);
            Assert.Equal(ResultErrorType.Validation, result.ErrorType);
        }

        await using MemoryStream valid = new(ValidPngBytes);
        ServiceResult<StoredImage> ok = await service.SaveImageAsync(valid, ValidPngBytes.Length);
        Assert.True(ok.IsSuccess);
    }

    [Fact]
    public async Task OpenReadAsync_PathTraversal_ReturnsNotFound()
    {
        using LocalFileStorageService service = CreateService(maxConcurrentWrites: 2);
        ServiceResult<Stream> result = await service.OpenReadAsync("../../appsettings.json");
        Assert.False(result.IsSuccess);
        Assert.Equal(ResultErrorType.NotFound, result.ErrorType);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private LocalFileStorageService CreateService(int maxConcurrentWrites)
    {
        FileStorageOptions options = new()
        {
            RootPath = _tempDir,
            MaxFileSizeBytes = 5 * 1024 * 1024,
            MaxConcurrentOperations = maxConcurrentWrites,
            ConcurrencyAcquireTimeoutMs = 500
        };

        return new LocalFileStorageService(
            Options.Create(options),
            new FakeHostEnvironment(_tempDir),
            TimeProvider.System,
            NullLogger<LocalFileStorageService>.Instance);
    }

    private sealed class FakeHostEnvironment(string rootPath) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "UnitTests";
        public string ContentRootPath { get; set; } = rootPath;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}

