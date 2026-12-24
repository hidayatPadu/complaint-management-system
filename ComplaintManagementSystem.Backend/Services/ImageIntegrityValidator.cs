using System.Buffers.Binary;

namespace ComplaintManagementSystem.Backend.Services;

internal static class ImageIntegrityValidator
{
    private const int MaxDimension = 16_384;
    private const int MinPngLength = 8 + 25 + 12; // Signature + IHDR chunk + IEND chunk
    private const int MinJpegLength = 12;
    private const int MinWebpLength = 20;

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
            bufferSize: 4096,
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

        // Semak penanda EOI (FF D9) di penghujung fail untuk mengesan gambar terpotong.
        stream.Seek(-2, SeekOrigin.End);
        byte[] eoi = new byte[2];
        int eoiRead = await stream.ReadAtLeastAsync(eoi, 2, throwOnEndOfStream: false, cancellationToken);
        if (eoiRead != 2 || eoi[0] != 0xFF || eoi[1] != 0xD9)
        {
            return false;
        }

        stream.Seek(0, SeekOrigin.Begin);
        byte[] marker = new byte[2];
        if (await stream.ReadAtLeastAsync(marker, 2, throwOnEndOfStream: false, cancellationToken) != 2 ||
            marker[0] != 0xFF || marker[1] != 0xD8)
        {
            return false;
        }

        byte[] segmentBuffer = new byte[7];
        while (stream.Position < fileLength - 2)
        {
            int nextByte = stream.ReadByte();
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
                markerCode = stream.ReadByte();
                if (markerCode == -1)
                {
                    return false;
                }
            } while (markerCode == 0xFF);

            if (markerCode is 0xD9 or 0xDA) // EOI atau SOS dicapai sebelum SOF
            {
                return false;
            }

            if (markerCode is 0x00 or 0x01 or >= 0xD0 and <= 0xD8)
            {
                continue;
            }

            if (await stream.ReadAtLeastAsync(marker, 2, throwOnEndOfStream: false, cancellationToken) != 2)
            {
                return false;
            }

            int segmentLength = BinaryPrimitives.ReadUInt16BigEndian(marker);
            if (segmentLength < 2 || stream.Position + (segmentLength - 2) > fileLength)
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

                if (await stream.ReadAtLeastAsync(segmentBuffer, 5, throwOnEndOfStream: false, cancellationToken) != 5)
                {
                    return false;
                }

                int height = BinaryPrimitives.ReadUInt16BigEndian(segmentBuffer.AsSpan(1, 2));
                int width = BinaryPrimitives.ReadUInt16BigEndian(segmentBuffer.AsSpan(3, 2));
                return width is > 0 and <= MaxDimension && height is > 0 and <= MaxDimension;
            }

            stream.Seek(segmentLength - 2, SeekOrigin.Current);
        }

        return false;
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
}

