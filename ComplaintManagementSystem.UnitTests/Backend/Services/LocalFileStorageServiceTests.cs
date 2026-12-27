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
        await service.DeleteAsync(saved.Value.StorageKey); // delete fail tiada tidak melontar ralat

        ServiceResult<Stream> missing = await service.OpenReadAsync(saved.Value.StorageKey);
        Assert.False(missing.IsSuccess);
        Assert.Equal(ResultErrorType.NotFound, missing.ErrorType);
    }

    [Fact]
    public async Task SaveImageAsync_RejectsEmptyOversizedAndLyingLengthStreams_WithKbMessage()
    {
        using LocalFileStorageService service = CreateService(maxConcurrentWrites: 2, maxFileSizeBytes: 2048);

        await using (MemoryStream empty = new([]))
        {
            ServiceResult<StoredImage> res = await service.SaveImageAsync(empty, 0);
            Assert.Equal(ResultErrorType.Validation, res.ErrorType);
        }

        await using (MemoryStream oversized = new(new byte[3000]))
        {
            ServiceResult<StoredImage> res = await service.SaveImageAsync(oversized, 3000);
            Assert.Equal(ResultErrorType.Validation, res.ErrorType);
            Assert.Contains("2 KB", res.ErrorMessage);
        }

        // Stream sebenar melebihi had walaupun fileLength yang diisytihar kecil.
        byte[] lyingBytes = [.. ValidPngBytes, .. new byte[3000]];
        await using (MemoryStream lying = new(lyingBytes))
        {
            ServiceResult<StoredImage> res = await service.SaveImageAsync(lying, 100);
            Assert.Equal(ResultErrorType.Validation, res.ErrorType);
            Assert.Contains("2 KB", res.ErrorMessage);
        }

        // Pastikan tiada fail yatim ditinggalkan.
        Assert.Empty(Directory.GetFiles(_tempDir, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task SaveImageAsync_WhenWriteSemaphoreSaturated_Returns503WhileReadsRemainUnblocked()
    {
        using LocalFileStorageService service = CreateService(maxConcurrentWrites: 2, timeoutMs: 200);

        string seedKey;
        await using (MemoryStream seed = new(ValidPngBytes))
        {
            ServiceResult<StoredImage> res = await service.SaveImageAsync(seed, ValidPngBytes.Length);
            Assert.True(res.IsSuccess);
            seedKey = res.Value!.StorageKey;
        }

        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        await using BlockingStream slow1 = new(ValidPngBytes, gate.Task);
        await using BlockingStream slow2 = new(ValidPngBytes, gate.Task);

        Task<ServiceResult<StoredImage>> t1 = service.SaveImageAsync(slow1, ValidPngBytes.Length);
        Task<ServiceResult<StoredImage>> t2 = service.SaveImageAsync(slow2, ValidPngBytes.Length);
        await Task.Delay(50);

        await using (MemoryStream third = new(ValidPngBytes))
        {
            ServiceResult<StoredImage> saturated = await service.SaveImageAsync(third, ValidPngBytes.Length);
            Assert.False(saturated.IsSuccess);
            Assert.Equal(ResultErrorType.ServiceUnavailable, saturated.ErrorType);
        }

        // Operasi baca tidak berkongsi semaphore tulis.
        ServiceResult<Stream> readWhileSaturated = await service.OpenReadAsync(seedKey);
        Assert.True(readWhileSaturated.IsSuccess);
        await readWhileSaturated.Value!.DisposeAsync();

        gate.SetResult();
        ServiceResult<StoredImage>[] completed = await Task.WhenAll(t1, t2);
        Assert.All(completed, r => Assert.True(r.IsSuccess));

        // Selepas permit dilepaskan, muat naik seterusnya mesti kembali berjaya.
        await using MemoryStream after = new(ValidPngBytes);
        ServiceResult<StoredImage> recovered = await service.SaveImageAsync(after, ValidPngBytes.Length);
        Assert.True(recovered.IsSuccess);
    }

    [Fact]
    public async Task SaveImageAsync_RepeatedInvalidImages_DoNotLeakPermitsOrLeaveFiles()
    {
        using LocalFileStorageService service = CreateService(maxConcurrentWrites: 2);

        for (int i = 0; i < 10; i++)
        {
            await using MemoryStream bad = new(TruncatedPngBytes);
            ServiceResult<StoredImage> result = await service.SaveImageAsync(bad, TruncatedPngBytes.Length);
            Assert.Equal(ResultErrorType.Validation, result.ErrorType);
        }

        Assert.Empty(Directory.GetFiles(_tempDir, "*", SearchOption.AllDirectories));

        await using MemoryStream valid = new(ValidPngBytes);
        ServiceResult<StoredImage> ok = await service.SaveImageAsync(valid, ValidPngBytes.Length);
        Assert.True(ok.IsSuccess);
    }

    [Theory]
    [InlineData("../../appsettings.json")]
    [InlineData("..\\..\\appsettings.json")]
    [InlineData("C:\\Windows\\System32\\drivers\\etc\\hosts")]
    [InlineData("2026/12/bad\0key.png")]
    [InlineData("")]
    public async Task OpenReadAsync_PathTraversalOrInvalidKey_ReturnsNotFound(string badKey)
    {
        using LocalFileStorageService service = CreateService(maxConcurrentWrites: 2);
        ServiceResult<Stream> result = await service.OpenReadAsync(badKey);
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

    private LocalFileStorageService CreateService(
        int maxConcurrentWrites,
        long maxFileSizeBytes = 5 * 1024 * 1024,
        int timeoutMs = 500)
    {
        FileStorageOptions options = new()
        {
            RootPath = _tempDir,
            MaxFileSizeBytes = maxFileSizeBytes,
            MaxConcurrentOperations = maxConcurrentWrites,
            ConcurrencyAcquireTimeoutMs = timeoutMs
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

    private sealed class BlockingStream(byte[] data, Task releaseGate) : Stream
    {
        private int _pos;
        private bool _blocked;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => data.Length;
        public override long Position { get => _pos; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (!_blocked && _pos >= 12)
            {
                _blocked = true;
                await releaseGate.WaitAsync(cancellationToken);
            }

            int remaining = data.Length - _pos;
            if (remaining <= 0)
            {
                return 0;
            }

            int toCopy = Math.Min(remaining, buffer.Length);
            data.AsSpan(_pos, toCopy).CopyTo(buffer.Span);
            _pos += toCopy;
            return toCopy;
        }
    }
}
