#if (Saas)
using ApiHost.Organisations;
#endif
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ApiHost.Identity;

public class JwtTokenService
{
    private readonly JwtOptions _options;

    public JwtTokenService(IOptions<JwtOptions> options)
    {
        _options = options.Value;
    }

#if (Saas)
    // organisationId: the organisation the user works in with this token (see Organisations/).
    // hasTwoFactor: the account is protected by two-factor authentication (OrganisationClaims.TwoFactor).
    public (string AccessToken, DateTimeOffset ExpiresAtUtc) CreateAccessToken(ApplicationUser user, IEnumerable<string> roles, Guid sessionId, Guid organisationId, bool hasTwoFactor, bool needsTwoFactorSetup)
#else
    public (string AccessToken, DateTimeOffset ExpiresAtUtc) CreateAccessToken(ApplicationUser user, IEnumerable<string> roles, Guid sessionId, bool needsTwoFactorSetup)
#endif
    {
        var expiresAtUtc = DateTimeOffset.UtcNow.AddMinutes(_options.AccessTokenLifetimeMinutes);

        var claims = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            [JwtRegisteredClaimNames.Sub] = user.Id,
            [JwtRegisteredClaimNames.Email] = user.Email ?? string.Empty,
            // The session, so Settings can tell which of the user's sessions is this one.
            [JwtRegisteredClaimNames.Sid] = sessionId.ToString(),
#if (Saas)
            [OrganisationClaims.OrganisationId] = organisationId.ToString(),
            [OrganisationClaims.TwoFactor] = hasTwoFactor ? "true" : "false",
#endif
        };

        if (needsTwoFactorSetup)
        {
            claims[RequiredTwoFactor.SetupClaim] = "true";
        }

        // One claim per role (a JSON array in the token), read by [Authorize(Roles = ...)].
        var roleNames = roles.ToArray();
        if (roleNames.Length > 0)
        {
            claims[ClaimTypes.Role] = roleNames;
        }

        var signingKey = new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(_options.SigningKey));
        var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);

        var handler = new JsonWebTokenHandler();
        var accessToken = handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            Claims = claims,
            Expires = expiresAtUtc.UtcDateTime,
            SigningCredentials = credentials
        });

        return (accessToken, expiresAtUtc);
    }

    public static string GenerateRefreshTokenPlaintext()
    {
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
    }

    public static string HashToken(string token)
    {
        var bytes = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(bytes);
    }

    // A new refresh token's expiry: RefreshTokenLifetimeDays from now, but never after the session
    // reaches SessionLifetimeDays.
    public DateTimeOffset RefreshTokenExpiry(DateTimeOffset sessionStartedAtUtc)
    {
        var expiry = DateTimeOffset.UtcNow.AddDays(_options.RefreshTokenLifetimeDays);
        var sessionEnd = sessionStartedAtUtc.AddDays(_options.SessionLifetimeDays);
        return _options.SessionLifetimeDays > 0 && sessionEnd < expiry ? sessionEnd : expiry;
    }
}
