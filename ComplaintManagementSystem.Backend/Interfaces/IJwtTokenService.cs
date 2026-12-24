using ComplaintManagementSystem.Backend.Models.Common;

namespace ComplaintManagementSystem.Backend.Interfaces;

public interface IJwtTokenService
{
    GeneratedToken GenerateToken(Guid userId, string nama, string role);
}
