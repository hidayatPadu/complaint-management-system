namespace ComplaintManagementSystem.Backend.Models.Common;

internal static class RowVersionToken
{
    private const int ExpectedByteLength = 8;
    private const int MaxBase64Length = 32;

    public static string Encode(byte[] rowVersion)
    {
        return Convert.ToBase64String(rowVersion);
    }

    public static bool TryDecode(string? rawToken, out byte[] rowVersion)
    {
        rowVersion = [];

        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return false;
        }

        string trimmed = rawToken.Trim();
        if (trimmed.Length > MaxBase64Length)
        {
            return false;
        }

        Span<byte> buffer = stackalloc byte[24];
        if (!Convert.TryFromBase64String(trimmed, buffer, out int bytesWritten) ||
            bytesWritten != ExpectedByteLength)
        {
            return false;
        }

        rowVersion = buffer[..ExpectedByteLength].ToArray();
        return true;
    }
}

