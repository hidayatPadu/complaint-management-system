using System.Buffers.Binary;
using System.Buffers.Text;

namespace ComplaintManagementSystem.Backend.Models.Common;

internal static class KeysetCursor
{
    private const int PayloadByteLength = 24;
    private const int EncodedCharLength = 32;

    public static string Encode(DateTime createdAtUtc, Guid id)
    {
        Span<byte> payload = stackalloc byte[PayloadByteLength];
        long ticks = DateTime.SpecifyKind(createdAtUtc, DateTimeKind.Utc).Ticks;

        BinaryPrimitives.WriteInt64BigEndian(payload[..8], ticks);
        id.TryWriteBytes(payload[8..], bigEndian: true, out _);

        return Base64Url.EncodeToString(payload);
    }

    public static bool TryDecode(string? rawCursor, out DateTime createdAtUtc, out Guid id)
    {
        createdAtUtc = default;
        id = Guid.Empty;

        if (string.IsNullOrWhiteSpace(rawCursor))
        {
            return false;
        }

        ReadOnlySpan<char> trimmed = rawCursor.AsSpan().Trim();
        if (trimmed.Length != EncodedCharLength)
        {
            return false;
        }

        Span<byte> payload = stackalloc byte[PayloadByteLength];
        if (!Base64Url.IsValid(trimmed) ||
            !Base64Url.TryDecodeFromChars(trimmed, payload, out int bytesWritten) ||
            bytesWritten != PayloadByteLength)
        {
            return false;
        }

        long ticks = BinaryPrimitives.ReadInt64BigEndian(payload[..8]);
        if (ticks < DateTime.MinValue.Ticks || ticks > DateTime.MaxValue.Ticks)
        {
            return false;
        }

        Guid parsedId = new(payload[8..], bigEndian: true);
        if (parsedId == Guid.Empty)
        {
            return false;
        }

        createdAtUtc = new DateTime(ticks, DateTimeKind.Utc);
        id = parsedId;
        return true;
    }
}

