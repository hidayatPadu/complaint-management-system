using System.Buffers;
using System.Globalization;
using ComplaintManagementSystem.Backend.Configuration;
using ComplaintManagementSystem.Backend.Interfaces;
using ComplaintManagementSystem.Backend.Models.Aduan;
using ComplaintManagementSystem.Backend.Models.Common;
using Microsoft.Extensions.Options;

namespace ComplaintManagementSystem.Backend.Services;

public sealed class LocalFileStorageService : IFileStorageService, IDisposable
{
    private const int HeaderBufferSize = 12;
    private const int CopyBufferSize = 81920;

    private readonly FileStorageOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<LocalFileStorageService> _logger;
    private readonly string _rootFullPathWithSeparator;
    private readonly SemaphoreSlim _ioSemaphore;
    private readonly TimeSpan _acquireTimeout;

    public LocalFileStorageService(
        IOptions<FileStorageOptions> options,
        IHostEnvironment hostEnvironment,
        TimeProvider timeProvider,
        ILogger<LocalFileStorageService> logger)
    {
        _options = options.Value;
        _timeProvider = timeProvider;
        _logger = logger;

        string rootFullPath = Path.IsPathRooted(_options.RootPath)
            ? Path.GetFullPath(_options.RootPath)
            : Path.GetFullPath(Path.Combine(hostEnvironment.ContentRootPath, _options.RootPath));

        _rootFullPathWithSeparator = rootFullPath.EndsWith(Path.DirectorySeparatorChar)
            ? rootFullPath
            : rootFullPath + Path.DirectorySeparatorChar;

        _ioSemaphore = new SemaphoreSlim(_options.MaxConcurrentOperations, _options.MaxConcurrentOperations);
        _acquireTimeout = TimeSpan.FromMilliseconds(_options.ConcurrencyAcquireTimeoutMs);
    }

    public async Task<ServiceResult<StoredImage>> SaveImageAsync(
        Stream fileStream,
        long fileLength,
        CancellationToken cancellationToken = default)
    {
        if (fileLength <= 0)
        {
            return ServiceResult<StoredImage>.Validation("Fail gambar tidak boleh kosong.");
        }

        if (fileLength > _options.MaxFileSizeBytes)
        {
            return ServiceResult<StoredImage>.Validation(
                $"Saiz gambar melebihi had maksimum {FormatMaxSize(_options.MaxFileSizeBytes)}.");
        }

        byte[] headerBuffer = new byte[HeaderBufferSize];
        int headerBytesRead = await fileStream.ReadAtLeastAsync(
            headerBuffer,
            HeaderBufferSize,
            throwOnEndOfStream: false,
            cancellationToken);

        if (!ImageIntegrityValidator.TryDetectFormat(
                headerBuffer.AsSpan(0, headerBytesRead),
                out string contentType,
                out string extension))
        {
            return ServiceResult<StoredImage>.Validation(
                "Format gambar tidak sah. Hanya JPEG, PNG, dan WebP dibenarkan.");
        }

        DateTimeOffset nowUtc = _timeProvider.GetUtcNow();
        string storageKey = $"{nowUtc:yyyy}/{nowUtc:MM}/{Guid.CreateVersion7(nowUtc):N}{extension}";

        if (!TryResolveSafePath(storageKey, out string destinationPath))
        {
            return ServiceResult<StoredImage>.Validation("Lokasi simpanan gambar tidak sah.");
        }

        bool acquired = await _ioSemaphore.WaitAsync(_acquireTimeout, cancellationToken);
        if (!acquired)
        {
            return ServiceResult<StoredImage>.ServiceUnavailable(
                "Pelayan sedang sibuk memproses fail gambar. Sila cuba sebentar lagi.");
        }

        bool writeSucceeded = false;
        byte[] copyBuffer = ArrayPool<byte>.Shared.Rent(CopyBufferSize);

        try
        {
            string? parentDirectory = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrEmpty(parentDirectory))
            {
                Directory.CreateDirectory(parentDirectory);
            }

            await using (FileStream destinationStream = new(
                destinationPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: CopyBufferSize,
                FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                long totalBytesWritten = headerBytesRead;
                await destinationStream.WriteAsync(
                    headerBuffer.AsMemory(0, headerBytesRead),
                    cancellationToken);

                while (true)
                {
                    int bytesRead = await fileStream.ReadAsync(copyBuffer.AsMemory(), cancellationToken);
                    if (bytesRead == 0)
                    {
                        break;
                    }

                    totalBytesWritten += bytesRead;
                    if (totalBytesWritten > _options.MaxFileSizeBytes)
                    {
                        return ServiceResult<StoredImage>.Validation(
                            $"Saiz gambar melebihi had maksimum {FormatMaxSize(_options.MaxFileSizeBytes)}.");
                    }

                    await destinationStream.WriteAsync(copyBuffer.AsMemory(0, bytesRead), cancellationToken);
                }

                await destinationStream.FlushAsync(cancellationToken);
            }

            // Sahkan struktur imej sebenar (dimensi, chunk/penanda akhir) bagi menolak fail rosak/terpotong.
            bool isIntegrityValid = await ImageIntegrityValidator.ValidateFileIntegrityAsync(
                destinationPath,
                contentType,
                cancellationToken);

            if (!isIntegrityValid)
            {
                return ServiceResult<StoredImage>.Validation(
                    "Fail gambar rosak atau tidak lengkap. Sila muat naik fail JPEG, PNG, atau WebP yang sah.");
            }

            writeSucceeded = true;
            return ServiceResult<StoredImage>.Success(new StoredImage(storageKey, contentType));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(copyBuffer);

            if (!writeSucceeded)
            {
                TryDeleteFileQuietly(destinationPath);
            }

            _ioSemaphore.Release();
        }
    }

    public async Task<ServiceResult<Stream>> OpenReadAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!TryResolveSafePath(storageKey, out string fullPath))
        {
            return ServiceResult<Stream>.NotFound("Gambar aduan tidak dijumpai.");
        }

        bool acquired = await _ioSemaphore.WaitAsync(_acquireTimeout, cancellationToken);
        if (!acquired)
        {
            return ServiceResult<Stream>.ServiceUnavailable(
                "Pelayan sedang sibuk memproses fail gambar. Sila cuba sebentar lagi.");
        }

        try
        {
            FileStream fileStream = new(
                fullPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: CopyBufferSize,
                FileOptions.Asynchronous | FileOptions.SequentialScan);

            Stream wrappedStream = new SemaphoreReleasingStream(fileStream, _ioSemaphore);
            return ServiceResult<Stream>.Success(wrappedStream);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            _ioSemaphore.Release();
            return ServiceResult<Stream>.NotFound("Gambar aduan tidak dijumpai.");
        }
        catch
        {
            _ioSemaphore.Release();
            throw;
        }
    }

    public Task DeleteAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (TryResolveSafePath(storageKey, out string fullPath))
        {
            TryDeleteFileQuietly(fullPath);
        }

        return Task.CompletedTask;
    }

    public void Dispose()
    {
        _ioSemaphore.Dispose();
    }

    private static string FormatMaxSize(long maxBytes)
    {
        const long bytesPerKilobyte = 1024;
        const long bytesPerMegabyte = 1024 * 1024;

        if (maxBytes < bytesPerMegabyte)
        {
            double kilobytes = maxBytes / (double)bytesPerKilobyte;
            return $"{kilobytes.ToString("0.##", CultureInfo.InvariantCulture)} KB";
        }

        double megabytes = maxBytes / (double)bytesPerMegabyte;
        return $"{megabytes.ToString("0.##", CultureInfo.InvariantCulture)} MB";
    }

    private bool TryResolveSafePath(string storageKey, out string fullPath)
    {
        fullPath = string.Empty;

        if (string.IsNullOrWhiteSpace(storageKey) ||
            Path.IsPathRooted(storageKey) ||
            storageKey.Contains('\0'))
        {
            return false;
        }

        string normalizedKey = storageKey.Replace('/', Path.DirectorySeparatorChar);
        string candidatePath = Path.GetFullPath(Path.Combine(_rootFullPathWithSeparator, normalizedKey));

        // Pastikan fail sentiasa berada di dalam folder storan (halang Path Traversal).
        if (!candidatePath.StartsWith(_rootFullPathWithSeparator, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        fullPath = candidatePath;
        return true;
    }

    private void TryDeleteFileQuietly(string fullPath)
    {
        try
        {
            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }
        }
        catch (IOException exception)
        {
            _logger.LogWarning(exception, "Gagal memadam fail gambar sementara di {FilePath}.", fullPath);
        }
    }

    private sealed class SemaphoreReleasingStream : Stream
    {
        private readonly Stream _innerStream;
        private readonly SemaphoreSlim _semaphore;
        private int _released;

        public SemaphoreReleasingStream(Stream innerStream, SemaphoreSlim semaphore)
        {
            _innerStream = innerStream;
            _semaphore = semaphore;
        }

        public override bool CanRead => _innerStream.CanRead;
        public override bool CanSeek => _innerStream.CanSeek;
        public override bool CanWrite => _innerStream.CanWrite;
        public override long Length => _innerStream.Length;

        public override long Position
        {
            get => _innerStream.Position;
            set => _innerStream.Position = value;
        }

        public override void Flush() => _innerStream.Flush();

        public override Task FlushAsync(CancellationToken cancellationToken) =>
            _innerStream.FlushAsync(cancellationToken);

        public override int Read(byte[] buffer, int offset, int count) =>
            _innerStream.Read(buffer, offset, count);

        public override int Read(Span<byte> buffer) => _innerStream.Read(buffer);

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            _innerStream.ReadAsync(buffer, offset, count, cancellationToken);

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            _innerStream.ReadAsync(buffer, cancellationToken);

        public override long Seek(long offset, SeekOrigin origin) => _innerStream.Seek(offset, origin);

        public override void SetLength(long value) => _innerStream.SetLength(value);

        public override void Write(byte[] buffer, int offset, int count) =>
            _innerStream.Write(buffer, offset, count);

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            _innerStream.WriteAsync(buffer, offset, count, cancellationToken);

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            _innerStream.WriteAsync(buffer, cancellationToken);

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _innerStream.Dispose();
                ReleaseOnce();
            }

            base.Dispose(disposing);
        }

        public override async ValueTask DisposeAsync()
        {
            try
            {
                await _innerStream.DisposeAsync();
            }
            finally
            {
                ReleaseOnce();
                await base.DisposeAsync();
            }
        }

        private void ReleaseOnce()
        {
            if (Interlocked.Exchange(ref _released, 1) == 0)
            {
                _semaphore.Release();
            }
        }
    }
}
