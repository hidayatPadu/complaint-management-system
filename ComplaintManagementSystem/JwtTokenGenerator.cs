using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using ComplaintManagementSystem.Interfaces;

namespace ComplaintManagementSystem;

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

public sealed class JwtTokenGeneratorV1 : IJwtTokenService
{
    private readonly JsonWebTokenHandler _tokenHandler = new();
    private readonly SigningCredentials _credentials;
    private readonly JwtOptions _options;
    private readonly TimeProvider _timeProvider;

    public JwtTokenGeneratorV1(IOptions<JwtOptions> option, TimeProvider timeProvider)
    {
        _options = option.Value;
        _timeProvider = timeProvider;

        // Kunci dan SigningCredentials dibina sekali sahaja (Singleton) untuk prestasi maksimum.
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SecretKey));
        _credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
    }

    public string GenerateToken(string userId, string nama)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        var descriptor = new SecurityTokenDescriptor
        {
            Claims = new Dictionary<string, object>(3)
            {
                [JwtRegisteredClaimNames.Sub] = userId,
                [JwtRegisteredClaimNames.Name] = nama,
                [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString()
            },
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            NotBefore = now,
            IssuedAt = now,
            Expires = now.AddMinutes(_options.ExpireMinutes),
            SigningCredentials = _credentials
        };

        return _tokenHandler.CreateToken(descriptor);
    }
}

