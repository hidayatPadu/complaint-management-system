using System.Globalization;

namespace ComplaintManagementSystem.Frontend.Domain;

public static class InputValidationHelper
{
    public const long MaxImageBytes = 5 * 1024 * 1024;
    public const int MaxDescriptionLength = 2000;
    public const int MaxCatatanAdminLength = 1000;
    public const int MinStudentAgeYears = 15;
    public const int MaxStudentAgeYears = 100;

    public static readonly IReadOnlySet<string> AllowedImageContentTypes =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "image/jpeg",
            "image/png",
            "image/webp"
        };

    private static readonly HashSet<string> AllowedImageExtensions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg",
            ".jpeg",
            ".png",
            ".webp"
        };

    public static string? ValidateNoMatrik(string? rawNoMatrik)
    {
        string normalized = rawNoMatrik?.Trim() ?? string.Empty;
        if (normalized.Length is < 3 or > 32)
        {
            return "No. Matrik mesti antara 3 hingga 32 aksara.";
        }

        foreach (char character in normalized)
        {
            if (!char.IsAsciiLetterOrDigit(character) && character is not ('-' or '_'))
            {
                return "No. Matrik hanya membenarkan huruf, nombor, '-' atau '_'.";
            }
        }

        return null;
    }

    public static string? ValidateEmail(string? rawEmail)
    {
        string normalized = rawEmail?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalized) || normalized.Length > 256)
        {
            return "Format emel tidak sah.";
        }

        foreach (char character in normalized)
        {
            if (char.IsWhiteSpace(character))
            {
                return "Emel tidak boleh mengandungi ruang kosong.";
            }
        }

        int atIndex = normalized.IndexOf('@');
        if (atIndex <= 0 || atIndex >= normalized.Length - 1 || normalized.LastIndexOf('@') != atIndex)
        {
            return "Format emel tidak sah.";
        }

        ReadOnlySpan<char> domain = normalized.AsSpan(atIndex + 1);
        int dotIndex = domain.IndexOf('.');
        int lastDotIndex = domain.LastIndexOf('.');
        if (dotIndex <= 0 || lastDotIndex >= domain.Length - 1 || domain.Contains("..", StringComparison.Ordinal))
        {
            return "Format emel tidak sah.";
        }

        return null;
    }

    public static string? ValidateNama(string? rawNama)
    {
        string trimmed = rawNama?.Trim() ?? string.Empty;
        if (trimmed.Length is < 2 or > 150)
        {
            return "Nama penuh mesti antara 2 hingga 150 aksara.";
        }

        return null;
    }

    public static string? ValidateDateOfBirth(DateOnly? dateOfBirth, DateOnly todayLocal)
    {
        if (!dateOfBirth.HasValue)
        {
            return "Tarikh lahir wajib diisi.";
        }

        DateOnly maxDob = todayLocal.AddYears(-MinStudentAgeYears);
        DateOnly minDob = todayLocal.AddYears(-MaxStudentAgeYears);

        if (dateOfBirth.Value < minDob || dateOfBirth.Value > maxDob)
        {
            return $"Umur pelajar mesti antara {MinStudentAgeYears} hingga {MaxStudentAgeYears} tahun.";
        }

        return null;
    }

    public static string? ValidateStrongPassword(string? password)
    {
        if (string.IsNullOrEmpty(password) || password.Length is < 8 or > 128)
        {
            return "Kata laluan mesti antara 8 hingga 128 aksara.";
        }

        bool hasUpper = false;
        bool hasLower = false;
        bool hasDigit = false;
        bool hasSymbol = false;

        foreach (char character in password)
        {
            if (char.IsUpper(character))
            {
                hasUpper = true;
            }
            else if (char.IsLower(character))
            {
                hasLower = true;
            }
            else if (char.IsDigit(character))
            {
                hasDigit = true;
            }
            else if (!char.IsWhiteSpace(character))
            {
                hasSymbol = true;
            }
        }

        if (!hasUpper || !hasLower || !hasDigit || !hasSymbol)
        {
            return "Kata laluan mesti mengandungi huruf besar, huruf kecil, nombor, dan simbol.";
        }

        return null;
    }

    public static string? ValidateImageFile(string? fileName, string? contentType, long sizeBytes)
    {
        if (sizeBytes <= 0)
        {
            return "Fail gambar tidak boleh kosong.";
        }

        if (sizeBytes > MaxImageBytes)
        {
            return $"Saiz gambar melebihi had maksimum {FormatFileSize(MaxImageBytes)}.";
        }

        string normalizedType = contentType?.Trim() ?? string.Empty;
        string extension = Path.GetExtension(fileName ?? string.Empty);

        bool hasValidContentType = !string.IsNullOrEmpty(normalizedType) &&
                                   AllowedImageContentTypes.Contains(normalizedType);
        bool hasValidExtension = !string.IsNullOrEmpty(extension) &&
                                 AllowedImageExtensions.Contains(extension);

        if (!hasValidContentType && !hasValidExtension)
        {
            return "Hanya fail gambar JPEG, PNG, dan WebP dibenarkan.";
        }

        return null;
    }

    public static string FormatFileSize(long bytes)
    {
        const long kb = 1024;
        const long mb = 1024 * 1024;

        if (bytes < kb)
        {
            return $"{bytes} B";
        }

        if (bytes < mb)
        {
            return $"{(bytes / (double)kb).ToString("0.##", CultureInfo.InvariantCulture)} KB";
        }

        return $"{(bytes / (double)mb).ToString("0.##", CultureInfo.InvariantCulture)} MB";
    }
}

