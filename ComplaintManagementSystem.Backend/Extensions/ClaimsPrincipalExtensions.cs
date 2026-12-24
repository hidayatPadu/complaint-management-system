using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ComplaintManagementSystem.Backend.Extensions;

public static class ClaimsPrincipalExtensions
{
    public static bool TryGetUserId(this ClaimsPrincipal user, out Guid userId)
    {
        string? subjectClaim = user.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return Guid.TryParse(subjectClaim, out userId) && userId != Guid.Empty;
    }
}
