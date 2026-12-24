using System.Text;
using ComplaintManagementSystem.Backend.Configuration;
using ComplaintManagementSystem.Backend.Interfaces;
using ComplaintManagementSystem.Backend.Models.Common;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ComplaintManagementSystem.Backend.Services;

public sealed class JwtTokenService : IJwtTokenService
{
    private readonly JsonWebTokenHandler _tokenHandler = new();
    private readonly SigningCredentials _credentials;
    private readonly JwtOptions _options;
    private readonly TimeProvider _timeProvider;

    public JwtTokenService(IOptions<JwtOptions> options, TimeProvider timeProvider)
    {
        _options = options.Value;
        _timeProvider = timeProvider;

        // Kunci dan SigningCredentials dibina sekali sahaja (Singleton) untuk prestasi maksimum.
        SymmetricSecurityKey key = new(Encoding.UTF8.GetBytes(_options.SecretKey));
        _credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
    }

    public GeneratedToken GenerateToken(Guid userId, string nama, string role)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(role);

        DateTime nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
        DateTime expiresAtUtc = nowUtc.AddMinutes(_options.ExpireMinutes);

        SecurityTokenDescriptor descriptor = new()
        {
            Claims = new Dictionary<string, object>(4)
            {
                [JwtRegisteredClaimNames.Sub] = userId.ToString(),
                [JwtRegisteredClaimNames.Name] = nama,
                ["role"] = role,
                [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString()
            },
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            NotBefore = nowUtc,
            IssuedAt = nowUtc,
            Expires = expiresAtUtc,
            SigningCredentials = _credentials
        };

        string token = _tokenHandler.CreateToken(descriptor);
        return new GeneratedToken(token, expiresAtUtc);
    }
}

