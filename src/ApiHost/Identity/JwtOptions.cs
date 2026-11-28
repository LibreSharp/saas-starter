namespace ApiHost.Identity;

public class JwtOptions
{
    public const string SectionName = "Jwt";
    public const int MinimumSigningKeyBytes = 32;
    public const string DevOnlyKeyMarker = "DEV_ONLY";

    public string SigningKey { get; set; } = string.Empty;
    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    public int AccessTokenLifetimeMinutes { get; set; } = 15;
    public int RefreshTokenLifetimeDays { get; set; } = 14;

    // How long a rotated refresh token is still accepted (see RefreshEndpoint): two tabs
    // refreshing at the same moment, or an app that lost the response to its refresh, aren't
    // taken for a stolen token. 0 turns it off.
    public int RefreshTokenReuseGraceSeconds { get; set; } = 30;
}
