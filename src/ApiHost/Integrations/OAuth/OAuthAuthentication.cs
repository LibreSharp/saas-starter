using System.Security.Claims;
using System.Text.Encodings.Web;
using ApiHost.Integrations.ApiKeys;
using ApiHost.Organisations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace ApiHost.Integrations.OAuth;

// Authenticates "Authorization: Bearer oat_..." requests, the access tokens this app's
// authorization server issued. The request acts as the person who approved the client, in the
// organisation they approved it for, with the scopes they approved: it carries the same claims as
// an API key (ApiKeyClaims), so tenancy, plan limits, rate limits and the read/write check work as
// they do for a key. A token stops working when it's revoked or expires, when its person leaves the
// organisation, or when the organisation is suspended or deleted.
public class OAuthAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IOAuthStore store,
    IOrganisationStore organisations,
    TimeProvider clock) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "OAuth";

    // How often LastUsedAt is written: not on every request.
    private static readonly TimeSpan TouchInterval = TimeSpan.FromMinutes(1);

    public static string? TokenFrom(HttpRequest request)
    {
        var header = request.Headers.Authorization.ToString();
        return header.StartsWith("Bearer " + OAuthSecrets.AccessPrefix, StringComparison.Ordinal) ? header["Bearer ".Length..].Trim() : null;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (TokenFrom(Request) is not { } secret)
        {
            return AuthenticateResult.NoResult();
        }

        var now = clock.GetUtcNow();
        var token = await store.FindTokenByHashAsync(OAuthSecrets.Hash(secret), Context.RequestAborted);
        if (token is not { Kind: OAuthTokenKinds.Access } || token.ExpiresAt <= now)
        {
            return AuthenticateResult.Fail("Unknown, revoked or expired access token");
        }

        var grant = await store.FindGrantAsync(token.GrantId, Context.RequestAborted);
        if (grant is not { RevokedAt: null })
        {
            return AuthenticateResult.Fail("The connection was revoked");
        }

        // Like a key, not subject to an organisation's two-factor requirement: the person
        // approved the client signed in, and can revoke it.
        if (!await organisations.CanWorkInAsync(grant.OrganisationId, grant.UserId, hasTwoFactor: true, Context.RequestAborted))
        {
            return AuthenticateResult.Fail("The person has left the organisation, or it's suspended");
        }

        if (grant.LastUsedAt is null || now - grant.LastUsedAt > TouchInterval)
        {
            await store.TouchGrantAsync(grant.Id, now, Context.RequestAborted);
        }

        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, grant.UserId),
                new Claim(OrganisationClaims.OrganisationId, grant.OrganisationId.ToString()),
                new Claim(ApiKeyClaims.KeyId, grant.Id.ToString()),
                new Claim(ApiKeyClaims.Scope, grant.Scopes.Contains(OAuthScopes.Write, StringComparer.Ordinal) ? ApiKeyScopes.Write : ApiKeyScopes.Read),
                new Claim(ApiKeyClaims.Name, grant.ClientName),
            ],
            SchemeName);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
    }
}
