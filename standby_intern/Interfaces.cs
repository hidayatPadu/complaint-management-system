namespace standby_intern.Interfaces;

public interface IJwtTokenService
{
    string GenerateToken(string userId, string nama);
}

