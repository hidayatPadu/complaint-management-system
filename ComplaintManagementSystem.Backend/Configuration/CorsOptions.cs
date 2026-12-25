using System.ComponentModel.DataAnnotations;

namespace ComplaintManagementSystem.Backend.Configuration;

public sealed class CorsOptions : IValidatableObject
{
    public const string SectionName = "Cors";

    public string[] AllowedOrigins { get; init; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        foreach (string origin in AllowedOrigins)
        {
            if (string.IsNullOrWhiteSpace(origin))
            {
                yield return new ValidationResult(
                    "Cors:AllowedOrigins tidak boleh mengandungi nilai kosong.",
                    [nameof(AllowedOrigins)]);
                continue;
            }

            if (string.Equals(origin.Trim(), "*", StringComparison.Ordinal))
            {
                yield return new ValidationResult(
                    "Cors:AllowedOrigins tidak membenarkan wildcard '*'. Nyatakan origin penuh yang sah.",
                    [nameof(AllowedOrigins)]);
                continue;
            }

            if (origin.EndsWith('/'))
            {
                yield return new ValidationResult(
                    $"Cors:AllowedOrigins tidak boleh berakhir dengan '/': '{origin}'.",
                    [nameof(AllowedOrigins)]);
                continue;
            }

            if (!Uri.TryCreate(origin, UriKind.Absolute, out Uri? uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
                uri.AbsolutePath != "/" ||
                !string.IsNullOrEmpty(uri.Query) ||
                !string.IsNullOrEmpty(uri.Fragment) ||
                !string.IsNullOrEmpty(uri.UserInfo))
            {
                yield return new ValidationResult(
                    $"Cors:AllowedOrigins mengandungi origin tidak sah: '{origin}'. Gunakan format skema://host[:port] tanpa path.",
                    [nameof(AllowedOrigins)]);
            }
        }
    }
}

