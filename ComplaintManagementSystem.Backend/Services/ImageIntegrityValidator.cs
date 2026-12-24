using System.Buffers;
using System.Buffers.Binary;

namespace ComplaintManagementSystem.Backend.Services;

internal static class ImageIntegrityValidator
{
    private const int MaxDimension = 16_384;
    private const int MinPngLength = 8 + 25 + 12; // Signature + IHDR chunk + IEND chunk
    private const int MinJpegLength = 12;
    private const int MinWebpLength = 20;
    private const int JpegTailScanBytes = 4096;
    private const int AsyncBufferSize = 4096;

    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] PngIhdrType = "IHDR"u8.ToArray();
    private static readonly byte[] PngIendChunk =
    [
        0x00, 0x00, 0x00, 0x00,
        0x49, 0x45, 0x4E, 0x44,
        0xAE, 0x42, 0x60, 0x82
    ];
    private static readonly byte[] RiffSignature = "RIFF"u8.ToArray();
    private static readonly byte[] WebpSignature = "WEBP"u8.ToArray();
    private static readonly byte[] Vp8Chunk = "VP8 "u8.ToArray();
    private static readonly byte[] Vp8lChunk = "VP8L"u8.ToArray();
    private static readonly byte[] Vp8xChunk = "VP8X"u8.ToArray();

    public static bool TryDetectFormat(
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

    public static async Task<bool> ValidateFileIntegrityAsync(
        string filePath,
        string contentType,
        CancellationToken cancellationToken)
    {
        await using FileStream stream = new(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: AsyncBufferSize,
            FileOptions.Asynchronous | FileOptions.RandomAccess);

        return contentType switch
        {
            "image/png" => await ValidatePngAsync(stream, cancellationToken),
            "image/jpeg" => await ValidateJpegAsync(stream, cancellationToken),
            "image/webp" => await ValidateWebpAsync(stream, cancellationToken),
            _ => false
        };
    }

    private static async Task<bool> ValidatePngAsync(FileStream stream, CancellationToken cancellationToken)
    {
        if (stream.Length < MinPngLength)
        {
            return false;
        }

        byte[] header = new byte[33];
        int headerRead = await stream.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);
        if (headerRead < header.Length)
        {
            return false;
        }

        ReadOnlySpan<byte> span = header;
        if (!span[..8].SequenceEqual(PngSignature))
        {
            return false;
        }

        uint ihdrLength = BinaryPrimitives.ReadUInt32BigEndian(span.Slice(8, 4));
        if (ihdrLength != 13 || !span.Slice(12, 4).SequenceEqual(PngIhdrType))
        {
            return false;
        }

        uint width = BinaryPrimitives.ReadUInt32BigEndian(span.Slice(16, 4));
        uint height = BinaryPrimitives.ReadUInt32BigEndian(span.Slice(20, 4));
        byte bitDepth = span[24];
        byte colorType = span[25];

        if (width is 0 or > MaxDimension || height is 0 or > MaxDimension)
        {
            return false;
        }

        if (bitDepth is not (1 or 2 or 4 or 8 or 16) || colorType is not (0 or 2 or 3 or 4 or 6))
        {
            return false;
        }

        stream.Seek(-PngIendChunk.Length, SeekOrigin.End);
        byte[] trailer = new byte[PngIendChunk.Length];
        int trailerRead = await stream.ReadAtLeastAsync(trailer, trailer.Length, throwOnEndOfStream: false, cancellationToken);
        return trailerRead == trailer.Length && trailer.AsSpan().SequenceEqual(PngIendChunk);
    }

    private static async Task<bool> ValidateJpegAsync(FileStream stream, CancellationToken cancellationToken)
    {
        long fileLength = stream.Length;
        if (fileLength < MinJpegLength)
        {
            return false;
        }

        bool hasValidSof = false;
        long sosOffset = -1;
        byte[] twoByteBuffer = new byte[2];
        byte[] sofHeaderBuffer = new byte[5];

        using (AsyncBufferedReader reader = new(stream))
        {
            if (!await reader.ReadExactAsync(twoByteBuffer, cancellationToken) ||
                twoByteBuffer[0] != 0xFF ||
                twoByteBuffer[1] != 0xD8)
            {
                return false;
            }

            while (reader.Position < fileLength)
            {
                int nextByte = await reader.ReadByteAsync(cancellationToken);
                if (nextByte == -1)
                {
                    return false;
                }

                if (nextByte != 0xFF)
                {
                    continue;
                }

                int markerCode;
                do
                {
                    markerCode = await reader.ReadByteAsync(cancellationToken);
                    if (markerCode == -1)
                    {
                        return false;
                    }
                } while (markerCode == 0xFF);

                // EOI sebelum SOS bermaksud tiada data imej sebenar.
                if (markerCode == 0xD9)
                {
                    return false;
                }

                // SOS dicapai: pastikan SOF sah sudah dijumpai terlebih dahulu.
                if (markerCode == 0xDA)
                {
                    if (!hasValidSof)
                    {
                        return false;
                    }

                    sosOffset = reader.Position;
                    break;
                }

                if (markerCode is 0x00 or 0x01 or >= 0xD0 and <= 0xD8)
                {
                    continue;
                }

                if (!await reader.ReadExactAsync(twoByteBuffer, cancellationToken))
                {
                    return false;
                }

                int segmentLength = BinaryPrimitives.ReadUInt16BigEndian(twoByteBuffer);
                if (segmentLength < 2 || reader.Position + (segmentLength - 2) > fileLength)
                {
                    return false;
                }

                bool isStartOfFrame = markerCode is
                    0xC0 or 0xC1 or 0xC2 or 0xC3 or
                    0xC5 or 0xC6 or 0xC7 or
                    0xC9 or 0xCA or 0xCB or
                    0xCD or 0xCE or 0xCF;

                if (isStartOfFrame)
                {
                    if (segmentLength < 7)
                    {
                        return false;
                    }

                    if (!await reader.ReadExactAsync(sofHeaderBuffer, cancellationToken))
                    {
                        return false;
                    }

                    int height = BinaryPrimitives.ReadUInt16BigEndian(sofHeaderBuffer.AsSpan(1, 2));
                    int width = BinaryPrimitives.ReadUInt16BigEndian(sofHeaderBuffer.AsSpan(3, 2));
                    if (width is 0 or > MaxDimension || height is 0 or > MaxDimension)
                    {
                        return false;
                    }

                    hasValidSof = true;

                    long remainingSofBytes = segmentLength - 7;
                    if (remainingSofBytes > 0 && !await reader.SkipAsync(remainingSofBytes, cancellationToken))
                    {
                        return false;
                    }
                }
                else
                {
                    long payloadLength = segmentLength - 2;
                    if (payloadLength > 0 && !await reader.SkipAsync(payloadLength, cancellationToken))
                    {
                        return false;
                    }
                }
            }
        }

        if (!hasValidSof || sosOffset < 0 || sosOffset >= fileLength - 1)
        {
            return false;
        }

        // Semak penanda EOI (FF D9) di penghujung fail dengan toleransi padding 0x00 (biasa pada kamera telefon).
        long tailLength = Math.Min(fileLength - sosOffset, JpegTailScanBytes);
        stream.Seek(fileLength - tailLength, SeekOrigin.Begin);

        byte[] tailBuffer = ArrayPool<byte>.Shared.Rent((int)tailLength);
        try
        {
            Memory<byte> tailMemory = tailBuffer.AsMemory(0, (int)tailLength);
            int bytesRead = await stream.ReadAtLeastAsync(tailMemory, (int)tailLength, throwOnEndOfStream: false, cancellationToken);
            if (bytesRead < 2)
            {
                return false;
            }

            int lastIndex = bytesRead - 1;
            while (lastIndex >= 1 && tailBuffer[lastIndex] == 0x00)
            {
                lastIndex--;
            }

            return lastIndex >= 1 &&
                   tailBuffer[lastIndex - 1] == 0xFF &&
                   tailBuffer[lastIndex] == 0xD9;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(tailBuffer);
        }
    }

    private static async Task<bool> ValidateWebpAsync(FileStream stream, CancellationToken cancellationToken)
    {
        if (stream.Length < MinWebpLength)
        {
            return false;
        }

        byte[] header = new byte[20];
        int read = await stream.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);
        if (read < header.Length)
        {
            return false;
        }

        ReadOnlySpan<byte> span = header;
        if (!span[..4].SequenceEqual(RiffSignature) || !span.Slice(8, 4).SequenceEqual(WebpSignature))
        {
            return false;
        }

        uint declaredRiffSize = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(4, 4));
        if (declaredRiffSize < 12 || (long)declaredRiffSize + 8 > stream.Length)
        {
            return false;
        }

        ReadOnlySpan<byte> subChunkType = span.Slice(12, 4);
        bool validSubChunk = subChunkType.SequenceEqual(Vp8Chunk) ||
                             subChunkType.SequenceEqual(Vp8lChunk) ||
                             subChunkType.SequenceEqual(Vp8xChunk);

        uint subChunkSize = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(16, 4));
        return validSubChunk && subChunkSize > 0 && (long)subChunkSize + 20 <= stream.Length;
    }

    private sealed class AsyncBufferedReader : IDisposable
    {
        private readonly FileStream _stream;
        private readonly byte[] _buffer;
        private int _offset;
        private int _count;

        public AsyncBufferedReader(FileStream stream)
        {
            _stream = stream;
            _buffer = ArrayPool<byte>.Shared.Rent(AsyncBufferSize);
        }

        public long Position { get; private set; }

        public async ValueTask<int> ReadByteAsync(CancellationToken cancellationToken)
        {
            if (_offset >= _count && !await FillAsync(cancellationToken))
            {
                return -1;
            }

            Position++;
            return _buffer[_offset++];
        }

        public async ValueTask<bool> ReadExactAsync(Memory<byte> destination, CancellationToken cancellationToken)
        {
            int written = 0;
            while (written < destination.Length)
            {
                if (_offset >= _count && !await FillAsync(cancellationToken))
                {
                    return false;
                }

                int available = _count - _offset;
                int toCopy = Math.Min(available, destination.Length - written);
                _buffer.AsSpan(_offset, toCopy).CopyTo(destination.Span.Slice(written, toCopy));

                _offset += toCopy;
                written += toCopy;
                Position += toCopy;
            }

            return true;
        }

        public ValueTask<bool> SkipAsync(long count, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (count <= 0)
            {
                return ValueTask.FromResult(true);
            }

            int bufferedRemaining = _count - _offset;
            if (count <= bufferedRemaining)
            {
                _offset += (int)count;
                Position += count;
                return ValueTask.FromResult(true);
            }

            long targetPosition = Position + count;
            if (targetPosition > _stream.Length)
            {
                return ValueTask.FromResult(false);
            }

            _stream.Seek(targetPosition, SeekOrigin.Begin);
            _offset = 0;
            _count = 0;
            Position = targetPosition;
            return ValueTask.FromResult(true);
        }

        public void Dispose()
        {
            ArrayPool<byte>.Shared.Return(_buffer);
        }

        private async ValueTask<bool> FillAsync(CancellationToken cancellationToken)
        {
            _offset = 0;
            _count = await _stream.ReadAsync(_buffer.AsMemory(0, AsyncBufferSize), cancellationToken);
            return _count > 0;
        }
    }
}
