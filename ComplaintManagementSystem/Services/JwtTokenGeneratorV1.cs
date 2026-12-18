using System.Text;
using ComplaintManagementSystem.Configuration;
using ComplaintManagementSystem.Interfaces;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ComplaintManagementSystem.Services;

public sealed class JwtTokenGeneratorV1 : IJwtTokenService
{
    private readonly JsonWebTokenHandler _tokenHandler = new();
    private readonly SigningCredentials _credentials;
    private readonly JwtOptions _options;
    private readonly TimeProvider _timeProvider;

    public JwtTokenGeneratorV1(IOptions<JwtOptions> options, TimeProvider timeProvider)
    {
        _options = options.Value;
        _timeProvider = timeProvider;

        // Kunci dan SigningCredentials dibina sekali sahaja (Singleton) untuk prestasi maksimum.
        SymmetricSecurityKey key = new(Encoding.UTF8.GetBytes(_options.SecretKey));
        _credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
    }

    public string GenerateToken(string userId, string nama)
    {
        DateTime now = _timeProvider.GetUtcNow().UtcDateTime;

        SecurityTokenDescriptor descriptor = new()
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

