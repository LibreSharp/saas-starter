using Wolverine.Http.Runtime.MultiTenancy;

namespace ApiHost.Organisations;

// Finds the organisation (the tenant) a request works in, or null if this resolver can't tell.
// Wolverine asks every registered resolver in turn, in the order they were registered, and the
// first answer wins; with none, the request has no tenant and tenanted data can't be read.
//
// The app registers AccessTokenTenantResolver first (OrganisationSetup), so a signed-in user, or
// an API key, always works in the organisation their token names. An app or a library can add
// its own after it, for requests without a token: for example, a public site per organisation
// found from the request's host name. Register them as singletons:
//
//   services.AddSingleton<ITenantResolver, HostNameTenantResolver>();
//
// A resolver only says which organisation's data a request reads; it doesn't make anyone a member.
// Endpoints that answer anonymous visitors this way must only show what the organisation has made
// public.
public interface ITenantResolver
{
    ValueTask<string?> ResolveAsync(HttpContext context);
}

// The organisation in the access token (OrganisationClaims.OrganisationId), checked against the
// user's membership when the token was issued, and on every request (OrganisationSetup).
public sealed class AccessTokenTenantResolver : ITenantResolver
{
    public ValueTask<string?> ResolveAsync(HttpContext context)
        => ValueTask.FromResult(context.User.FindFirst(OrganisationClaims.OrganisationId)?.Value);
}

// Wolverine's tenant detection (Program.cs), asking the app's resolvers in order.
public sealed class TenantResolvers(IEnumerable<ITenantResolver> resolvers) : ITenantDetection
{
    private readonly ITenantResolver[] _resolvers = [.. resolvers];

    public async ValueTask<string?> DetectTenant(HttpContext context)
    {
        foreach (var resolver in _resolvers)
        {
            if (await resolver.ResolveAsync(context) is { Length: > 0 } tenantId)
            {
                return tenantId;
            }
        }

        return null;
    }
}
