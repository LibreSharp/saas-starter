using System.Security.Claims;

namespace ApiHost.Organisations;

public static class OrganisationClaims
{
    // The claim in the access token that names the organisation the user is working in. It's the
    // tenant id of every request that has it (AccessTokenTenantResolver), so queries of tenanted
    // data (Todos) only ever see that organisation's.
    public const string OrganisationId = "org";

    // "true" in the access token when the user's account is protected by two-factor
    // authentication, so organisations that require it can be checked on every request without
    // loading the user (OrganisationSetup).
    public const string TwoFactor = "tfa";

    public static bool HasTwoFactor(this ClaimsPrincipal user)
        => string.Equals(user.FindFirstValue(TwoFactor), "true", StringComparison.Ordinal);

    // Only call from [Authorize] endpoints: every access token carries the claim.
    public static Guid GetOrganisationId(this ClaimsPrincipal user)
        => Guid.TryParse(user.FindFirstValue(OrganisationId), out var id)
            ? id
            : throw new InvalidOperationException("Access token has no organisation claim");
}
