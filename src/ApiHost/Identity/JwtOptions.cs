namespace ApiHost.Identity;

public class JwtOptions
{
    public const string SectionName = "Jwt";
    public const int MinimumSigningKeyBytes = 32;
    public const string DevOnlyKeyMarker = "DEV_ONLY";

    public string SigningKey { get; set; } = string.Empty;
    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;

    // How long an access token works. Nothing can revoke one before it expires, so keep it short.
    public int AccessTokenLifetimeMinutes { get; set; } = 15;

    // How long a session lasts unused: each refresh token expires this long after it was issued,
    // and every refresh issues a new one.
    public int RefreshTokenLifetimeDays { get; set; } = 14;

    // How long a session lasts at most, however often it's used: then the user signs in again
    // (NIST SP 800-63B's 30 days for AAL1). 0 lets sessions last as long as they're used.
    public int SessionLifetimeDays { get; set; } = 30;

    // How long a rotated refresh token is still accepted (see RefreshEndpoint): two tabs
    // refreshing at the same moment, or an app that lost the response to its refresh, aren't
    // taken for a stolen token. 0 turns it off.
    public int RefreshTokenReuseGraceSeconds { get; set; } = 30;
}
