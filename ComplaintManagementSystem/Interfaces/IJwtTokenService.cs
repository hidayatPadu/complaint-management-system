using ComplaintManagementSystem.Models.Common;

namespace ComplaintManagementSystem.Interfaces;

public interface IJwtTokenService
{
    GeneratedToken GenerateToken(Guid userId, string nama, string role);
}
