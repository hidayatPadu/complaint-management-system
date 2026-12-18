namespace ComplaintManagementSystem.Interfaces;

public interface IJwtTokenService
{
    string GenerateToken(string userId, string nama);
}

