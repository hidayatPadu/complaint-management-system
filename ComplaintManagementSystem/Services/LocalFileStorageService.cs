using System.Buffers;
using ComplaintManagementSystem.Configuration;
using ComplaintManagementSystem.Interfaces;
using ComplaintManagementSystem.Models.Aduan;
using ComplaintManagementSystem.Models.Common;
using Microsoft.Extensions.Options;

namespace ComplaintManagementSystem.Services;

public sealed class LocalFileStorageService : IFileStorageService
{
    private const int HeaderBufferSize = 12;
    private const int CopyBufferSize = 81920;

    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] RiffSignature = "RIFF"u8.ToArray();
    private static readonly byte[] WebpSignature = "WEBP"u8.ToArray();

    private readonly FileStorageOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<LocalFileStorageService> _logger;
    private readonly string _rootFullPathWithSeparator;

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
                $"Saiz gambar melebihi had maksimum {_options.MaxFileSizeBytes / (1024 * 1024)} MB.");
        }

        byte[] headerBuffer = new byte[HeaderBufferSize];
        int headerBytesRead = await fileStream.ReadAtLeastAsync(
            headerBuffer,
            HeaderBufferSize,
            throwOnEndOfStream: false,
            cancellationToken);

        if (!TryDetectImageFormat(headerBuffer.AsSpan(0, headerBytesRead), out string contentType, out string extension))
        {
            return ServiceResult<StoredImage>.Validation("Format gambar tidak sah. Hanya JPEG, PNG, dan WebP dibenarkan.");
        }

        DateTimeOffset nowUtc = _timeProvider.GetUtcNow();
        string storageKey = $"{nowUtc:yyyy}/{nowUtc:MM}/{Guid.CreateVersion7(nowUtc):N}{extension}";

        if (!TryResolveSafePath(storageKey, out string destinationPath))
        {
            return ServiceResult<StoredImage>.Validation("Lokasi simpanan gambar tidak sah.");
        }

        string? parentDirectory = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrEmpty(parentDirectory))
        {
            Directory.CreateDirectory(parentDirectory);
        }

        bool writeSucceeded = false;
        byte[] copyBuffer = ArrayPool<byte>.Shared.Rent(CopyBufferSize);

        try
        {
            await using FileStream destinationStream = new(
                destinationPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: CopyBufferSize,
                FileOptions.Asynchronous | FileOptions.SequentialScan);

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
                        $"Saiz gambar melebihi had maksimum {_options.MaxFileSizeBytes / (1024 * 1024)} MB.");
                }

                await destinationStream.WriteAsync(copyBuffer.AsMemory(0, bytesRead), cancellationToken);
            }

            await destinationStream.FlushAsync(cancellationToken);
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
        }
    }

    public Task<Stream?> OpenReadAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!TryResolveSafePath(storageKey, out string fullPath) || !File.Exists(fullPath))
        {
            return Task.FromResult<Stream?>(null);
        }

        Stream stream = new FileStream(
            fullPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: CopyBufferSize,
            FileOptions.Asynchronous | FileOptions.SequentialScan);

        return Task.FromResult<Stream?>(stream);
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

    private static bool TryDetectImageFormat(
        ReadOnlySpan<byte> header,
        out string contentType,
        out string extension)
    {
        // JPEG: FF D8 FF
        if (header.Length >= 3 &&
            header[0] == 0xFF &&
            header[1] == 0xD8 &&
            header[2] == 0xFF)
        {
            contentType = "image/jpeg";
            extension = ".jpg";
            return true;
        }

        // PNG: 89 50 4E 47 0D 0A 1A 0A
        if (header.Length >= PngSignature.Length &&
            header[..PngSignature.Length].SequenceEqual(PngSignature))
        {
            contentType = "image/png";
            extension = ".png";
            return true;
        }

        // WebP: RIFF....WEBP
        if (header.Length >= 12 &&
            header[..4].SequenceEqual(RiffSignature) &&
            header.Slice(8, 4).SequenceEqual(WebpSignature))
        {
            contentType = "image/webp";
            extension = ".webp";
            return true;
        }

        contentType = string.Empty;
        extension = string.Empty;
        return false;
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
}

