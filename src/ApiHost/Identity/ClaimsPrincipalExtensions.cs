using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ApiHost.Identity;

public static class ClaimsPrincipalExtensions
{
    // Only call from [Authorize] endpoints; an authenticated JWT always carries a sub claim.
    public static string GetUserId(this ClaimsPrincipal user)
    {
        return user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? user.FindFirstValue(JwtRegisteredClaimNames.Sub)
            ?? throw new InvalidOperationException("Authenticated user has no subject claim");
    }

    // The session (sign-in) this access token belongs to; see RefreshToken.SessionId.
    public static Guid? GetSessionId(this ClaimsPrincipal user)
        => Guid.TryParse(user.FindFirstValue(ClaimTypes.Sid) ?? user.FindFirstValue(JwtRegisteredClaimNames.Sid), out var id) ? id : null;
}
