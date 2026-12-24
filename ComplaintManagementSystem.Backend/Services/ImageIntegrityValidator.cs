using System.Buffers;
using System.Buffers.Binary;

namespace ComplaintManagementSystem.Backend.Services;

internal static class ImageIntegrityValidator
{
    private const int MaxDimension = 16_384;
    private const int MinPngLength = 8 + 25 + 12 + 12; // Signature + IHDR + minimal IDAT + IEND
    private const int MinJpegLength = 12;
    private const int MinWebpLength = 25;
    private const int JpegTailScanBytes = 4096;
    private const int AsyncBufferSize = 4096;
    private const uint MaxPngChunkLength = 0x7FFF_FFFFu;

    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] PngIhdrType = "IHDR"u8.ToArray();
    private static readonly byte[] PngIdatType = "IDAT"u8.ToArray();
    private static readonly byte[] PngIendType = "IEND"u8.ToArray();
    private static readonly byte[] PngIendCrc = [0xAE, 0x42, 0x60, 0x82];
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
        long fileLength = stream.Length;
        if (fileLength < MinPngLength)
        {
            return false;
        }

        byte[] signature = new byte[8];
        byte[] chunkHeader = new byte[8];
        byte[] ihdrData = new byte[13];
        byte[] crcBuffer = new byte[4];

        using AsyncBufferedReader reader = new(stream);

        if (!await reader.ReadExactAsync(signature, cancellationToken) ||
            !signature.AsSpan().SequenceEqual(PngSignature))
        {
            return false;
        }

        // Chunk pertama wajib IHDR sepanjang 13 bait bersama CRC 4 bait.
        if (!await reader.ReadExactAsync(chunkHeader, cancellationToken))
        {
            return false;
        }

        uint ihdrLength = BinaryPrimitives.ReadUInt32BigEndian(chunkHeader.AsSpan(0, 4));
        if (ihdrLength != 13 || !chunkHeader.AsSpan(4, 4).SequenceEqual(PngIhdrType))
        {
            return false;
        }

        if (!await reader.ReadExactAsync(ihdrData, cancellationToken))
        {
            return false;
        }

        uint width = BinaryPrimitives.ReadUInt32BigEndian(ihdrData.AsSpan(0, 4));
        uint height = BinaryPrimitives.ReadUInt32BigEndian(ihdrData.AsSpan(4, 4));
        byte bitDepth = ihdrData[8];
        byte colorType = ihdrData[9];
        byte compression = ihdrData[10];
        byte filter = ihdrData[11];
        byte interlace = ihdrData[12];

        if (width is 0 or > MaxDimension ||
            height is 0 or > MaxDimension ||
            bitDepth is not (1 or 2 or 4 or 8 or 16) ||
            colorType is not (0 or 2 or 3 or 4 or 6) ||
            compression != 0 ||
            filter != 0 ||
            interlace is not (0 or 1))
        {
            return false;
        }

        if (!await reader.SkipAsync(4, cancellationToken))
        {
            return false;
        }

        bool hasNonEmptyIdat = false;
        while (reader.Position < fileLength)
        {
            if (!await reader.ReadExactAsync(chunkHeader, cancellationToken))
            {
                return false;
            }

            uint chunkLength = BinaryPrimitives.ReadUInt32BigEndian(chunkHeader.AsSpan(0, 4));
            if (chunkLength > MaxPngChunkLength)
            {
                return false;
            }

            long remainingBytes = fileLength - reader.Position;
            if ((long)chunkLength + 4 > remainingBytes)
            {
                return false;
            }

            ReadOnlySpan<byte> chunkType = chunkHeader.AsSpan(4, 4);
            if (chunkType.SequenceEqual(PngIdatType))
            {
                if (chunkLength > 0)
                {
                    hasNonEmptyIdat = true;
                }

                if (!await reader.SkipAsync((long)chunkLength + 4, cancellationToken))
                {
                    return false;
                }
            }
            else if (chunkType.SequenceEqual(PngIendType))
            {
                if (chunkLength != 0)
                {
                    return false;
                }

                if (!await reader.ReadExactAsync(crcBuffer, cancellationToken))
                {
                    return false;
                }

                bool validCrc = crcBuffer.AsSpan().SequenceEqual(PngIendCrc);
                bool endsCleanly = reader.Position == fileLength;
                return hasNonEmptyIdat && validCrc && endsCleanly;
            }
            else
            {
                if (!await reader.SkipAsync((long)chunkLength + 4, cancellationToken))
                {
                    return false;
                }
            }
        }

        return false;
    }

    private static async Task<bool> ValidateJpegAsync(FileStream stream, CancellationToken cancellationToken)
    {
        long fileLength = stream.Length;
        if (fileLength < MinJpegLength)
        {
            return false;
        }

        bool hasValidSof = false;
        long sosDataStart = -1;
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

                // SOS dicapai: pastikan SOF sah sudah dijumpai dan panjang header SOS >= 8 (Ls = 6 + 2*Ns).
                if (markerCode == 0xDA)
                {
                    if (!hasValidSof || !await reader.ReadExactAsync(twoByteBuffer, cancellationToken))
                    {
                        return false;
                    }

                    int sosLength = BinaryPrimitives.ReadUInt16BigEndian(twoByteBuffer);
                    long candidateDataStart = reader.Position + (sosLength - 2);
                    if (sosLength < 8 || candidateDataStart > fileLength - 2)
                    {
                        return false;
                    }

                    sosDataStart = candidateDataStart;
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

        if (!hasValidSof || sosDataStart < 0 || sosDataStart >= fileLength - 1)
        {
            return false;
        }

        // Semak penanda EOI (FF D9) di penghujung fail dengan toleransi padding 0x00 (biasa pada kamera telefon).
        long tailLength = Math.Min(fileLength - sosDataStart, JpegTailScanBytes);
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
        long fileLength = stream.Length;
        if (fileLength < MinWebpLength)
        {
            return false;
        }

        byte[] header = new byte[30];
        int read = await stream.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);
        if (read < MinWebpLength)
        {
            return false;
        }

        ReadOnlySpan<byte> span = header.AsSpan(0, read);
        if (!span[..4].SequenceEqual(RiffSignature) || !span.Slice(8, 4).SequenceEqual(WebpSignature))
        {
            return false;
        }

        uint declaredRiffSize = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(4, 4));
        long riffEnd = (long)declaredRiffSize + 8;
        if (declaredRiffSize < 12 || riffEnd > fileLength || fileLength - riffEnd > 1)
        {
            return false;
        }

        ReadOnlySpan<byte> subChunkType = span.Slice(12, 4);
        uint subChunkSize = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(16, 4));
        if (subChunkSize == 0 || (long)subChunkSize + 20 > fileLength)
        {
            return false;
        }

        if (subChunkType.SequenceEqual(Vp8Chunk))
        {
            // Lossy VP8 bitstream header (sekurang-kurangnya 10 bait): keyframe bit = 0, start code 9D 01 2A.
            if (subChunkSize < 10 || read < 30)
            {
                return false;
            }

            bool isKeyFrame = (span[20] & 0x01) == 0;
            bool validStartCode = span[23] == 0x9D && span[24] == 0x01 && span[25] == 0x2A;
            if (!isKeyFrame || !validStartCode)
            {
                return false;
            }

            int width = BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(26, 2)) & 0x3FFF;
            int height = BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(28, 2)) & 0x3FFF;
            return width is > 0 and <= MaxDimension && height is > 0 and <= MaxDimension;
        }

        if (subChunkType.SequenceEqual(Vp8lChunk))
        {
            // Lossless VP8L bitstream header (sekurang-kurangnya 5 bait): signature 0x2F, version 0.
            if (subChunkSize < 5 || read < 25 || span[20] != 0x2F)
            {
                return false;
            }

            uint bits = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(21, 4));
            uint version = (bits >> 29) & 0x07u;
            int width = (int)(bits & 0x3FFFu) + 1;
            int height = (int)((bits >> 14) & 0x3FFFu) + 1;
            return version == 0 && width is > 0 and <= MaxDimension && height is > 0 and <= MaxDimension;
        }

        if (subChunkType.SequenceEqual(Vp8xChunk))
        {
            // Extended VP8X header: tepat 10 bait, bit reserved = 0, wajib diikuti data tambahan.
            if (subChunkSize != 10 || read < 30 || fileLength <= 30)
            {
                return false;
            }

            bool reservedZero = (span[20] & 0xC1) == 0 && span[21] == 0 && span[22] == 0 && span[23] == 0;
            if (!reservedZero)
            {
                return false;
            }

            int width = (span[24] | (span[25] << 8) | (span[26] << 16)) + 1;
            int height = (span[27] | (span[28] << 8) | (span[29] << 16)) + 1;
            return width is > 0 and <= MaxDimension && height is > 0 and <= MaxDimension;
        }

        return false;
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
