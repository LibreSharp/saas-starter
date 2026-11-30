using System.Security.Claims;
using ApiHost.Organisations;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ApiHost.Tests;

// The order the app's ITenantResolvers are asked in, and the access token's resolver. No app or
// database needed.
public class TenantResolutionTests
{
    private sealed class Fixed(string? tenantId) : ITenantResolver
    {
        public int Calls { get; private set; }

        public ValueTask<string?> ResolveAsync(HttpContext context)
        {
            Calls++;
            return ValueTask.FromResult(tenantId);
        }
    }

    private static HttpContext SignedInTo(string? organisationId) => new DefaultHttpContext
    {
        User = new ClaimsPrincipal(new ClaimsIdentity(
            organisationId is null ? [] : [new Claim(OrganisationClaims.OrganisationId, organisationId)], "test")),
    };

    [Fact]
    public async Task the_first_resolver_with_an_answer_wins_and_the_rest_are_not_asked()
    {
        var none = new Fixed(null);
        var empty = new Fixed("");
        var found = new Fixed("org-2");
        var later = new Fixed("org-3");

        var tenant = await new TenantResolvers([none, empty, found, later]).DetectTenant(new DefaultHttpContext());

        Assert.Equal("org-2", tenant);
        Assert.Equal(1, none.Calls);
        Assert.Equal(0, later.Calls);
    }

    [Fact]
    public async Task no_answer_means_no_tenant()
    {
        Assert.Null(await new TenantResolvers([new Fixed(null)]).DetectTenant(new DefaultHttpContext()));
        Assert.Null(await new TenantResolvers([]).DetectTenant(new DefaultHttpContext()));
    }

    [Fact]
    public async Task the_access_token_names_the_organisation_and_comes_before_others()
    {
        var byHost = new Fixed("org-from-host");
        var resolvers = new TenantResolvers([new AccessTokenTenantResolver(), byHost]);

        Assert.Equal("org-1", await resolvers.DetectTenant(SignedInTo("org-1")));
        Assert.Equal(0, byHost.Calls);

        // An anonymous visitor (no token): the next resolver answers.
        Assert.Equal("org-from-host", await resolvers.DetectTenant(SignedInTo(null)));
    }

    [Fact]
    public void the_app_registers_the_access_token_resolver_first()
    {
        var services = new ServiceCollection();
        services.AddOrganisations(new ConfigurationBuilder().Build());
        services.AddSingleton<ITenantResolver, Fixed>(_ => new Fixed("later"));

        var resolvers = services.Where(d => d.ServiceType == typeof(ITenantResolver)).ToList();
        Assert.Equal(typeof(AccessTokenTenantResolver), resolvers[0].ImplementationType);
        Assert.Equal(2, resolvers.Count);
    }
}
