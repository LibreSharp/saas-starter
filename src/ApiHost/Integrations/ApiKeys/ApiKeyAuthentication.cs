using ApiHost.Billing;
using ApiHost.Localization;
using System.Security.Claims;
using System.Text.Encodings.Web;
using ApiHost.Identity;
using ApiHost.Organisations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace ApiHost.Integrations.ApiKeys;

public static class ApiKeyClaims
{
    // Present only on requests made with an API key: the key's id, and its scope.
    public const string KeyId = "api_key";
    public const string Scope = "api_key_scope";

    // The key's name, or the connected app's (for the MCP tool-call log).
    public const string Name = "api_key_name";

    public static bool IsApiKey(this ClaimsPrincipal user) => user.HasClaim(c => c.Type == KeyId);

    // A user's login can do everything; a key only what its scope allows.
    public static bool CanWrite(this ClaimsPrincipal user)
        => !user.IsApiKey() || user.FindFirstValue(Scope) == ApiKeyScopes.Write;
}

// Authenticates "Authorization: Bearer sk_..." requests. The request acts as the member who created
// the key, in the key's organisation, so tenancy, plan limits and realtime updates work as they do
// for that member's own requests. A key stops working when it's revoked or expires, when that member
// leaves, while an admin has their account locked, or when the organisation is suspended or deleted.
public class ApiKeyAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IApiKeyStore keys,
    IOrganisationStore organisations,
    UserManager<ApplicationUser> users,
    TimeProvider clock) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "ApiKey";

    // How often LastUsedAt is written: not on every request.
    private static readonly TimeSpan TouchInterval = TimeSpan.FromMinutes(1);

    public static string? KeyFrom(HttpRequest request)
    {
        var header = request.Headers.Authorization.ToString();
        return header.StartsWith("Bearer " + ApiKeySecrets.Prefix, StringComparison.Ordinal) ? header["Bearer ".Length..].Trim() : null;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (KeyFrom(Request) is not { } secret)
        {
            return AuthenticateResult.NoResult();
        }

        var key = await keys.FindByHashAsync(ApiKeySecrets.Hash(secret), Context.RequestAborted);
        var now = clock.GetUtcNow();
        if (key is null || key.IsExpired(now))
        {
            return AuthenticateResult.Fail("Unknown, revoked or expired API key");
        }

        // An API key is its own credential, so an organisation's two-factor requirement doesn't
        // apply to it (hasTwoFactor: true); owners revoke keys they no longer trust.
        if (!await organisations.CanWorkInAsync(key.OrganisationId, key.CreatedByUserId, hasTwoFactor: true, Context.RequestAborted))
        {
            return AuthenticateResult.Fail("The key's creator has left its organisation, or it's suspended");
        }

        // An admin's lock, not a lockout from failed logins: someone guessing the password mustn't
        // be able to stop the organisation's integrations.
        if (await users.FindByIdAsync(key.CreatedByUserId) is not { } creator || creator.IsLockedByAdmin())
        {
            return AuthenticateResult.Fail("The key's creator is locked");
        }

        if (key.LastUsedAt is null || now - key.LastUsedAt > TouchInterval)
        {
            await keys.TouchAsync(key.Id, now, Context.RequestAborted);
        }

        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, key.CreatedByUserId),
                new Claim(OrganisationClaims.OrganisationId, key.OrganisationId.ToString()),
                new Claim(ApiKeyClaims.KeyId, key.Id.ToString()),
                new Claim(ApiKeyClaims.Scope, key.Scope),
                new Claim(ApiKeyClaims.Name, key.Name),
            ],
            SchemeName);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
    }
}

// Keeps API keys to the paths they're for (ApiKeyOptions.AllowedPaths), and read keys to reading.
// Runs after authentication, before the endpoint.
public class ApiKeyRestrictions(RequestDelegate next, IOptions<ApiKeyOptions> options)
{
    public async Task InvokeAsync(HttpContext context, Entitlements entitlements)
    {
        var user = context.User;
        if (user.IsApiKey())
        {
            // Integrations are a plan feature (PlanFeatures.Integrations): without it, 402 Payment Required.
            var organisationId = user.GetOrganisationId();
            if (!await entitlements.IsEnabledAsync(organisationId, PlanFeatures.Integrations, context.RequestAborted))
            {
                await Results.Problem(await entitlements.RequireFeatureAsync(organisationId, PlanFeatures.Integrations, context.RequestAborted)).ExecuteAsync(context);
                return;
            }

            var path = context.Request.Path;
            if (!options.Value.AllowedPaths.Any(allowed => path.StartsWithSegments(allowed, StringComparison.OrdinalIgnoreCase)))
            {
                await Refuse(context, "API keys can't be used here: sign in instead.");
                return;
            }

            // MCP requests are all POSTs: the scope is checked per tool (McpRules.RequireWriteScope).
            var reads = HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method);
            if (!reads && !user.CanWrite() && !path.StartsWithSegments(IntegrationsSetup.McpPath, StringComparison.OrdinalIgnoreCase))
            {
                await Refuse(context, "This API key can only read.");
                return;
            }
        }

        await next(context);
    }

    private static Task Refuse(HttpContext context, string detail)
        => Results.Problem(detail: Texts.T(detail), statusCode: StatusCodes.Status403Forbidden).ExecuteAsync(context);
}
