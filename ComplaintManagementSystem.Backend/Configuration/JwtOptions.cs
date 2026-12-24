using System.ComponentModel.DataAnnotations;

namespace ComplaintManagementSystem.Backend.Configuration;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required(ErrorMessage = "Jwt:SecretKey wajib ditetapkan (guna User Secrets atau Environment Variable)")]
    [MinLength(32, ErrorMessage = "Jwt:SecretKey mesti sekurang-kurangnya 32 aksara untuk HS256")]
    public string SecretKey { get; init; } = string.Empty;

    [Required]
    public string Issuer { get; init; } = string.Empty;

    [Required]
    public string Audience { get; init; } = string.Empty;

    [Range(1, 1440)]
    public int ExpireMinutes { get; init; } = 60;
}

