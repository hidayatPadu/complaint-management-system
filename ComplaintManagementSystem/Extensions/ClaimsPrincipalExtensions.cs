using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ComplaintManagementSystem.Extensions;

public static class ClaimsPrincipalExtensions
{
    public static bool TryGetUserId(this ClaimsPrincipal user, out Guid userId)
    {
        string? subjectClaim = user.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return Guid.TryParse(subjectClaim, out userId) && userId != Guid.Empty;
    }

    public static bool TryGetPelajarId(this ClaimsPrincipal user, out Guid pelajarId)
    {
        return user.TryGetUserId(out pelajarId);
    }
}
