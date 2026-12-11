using Marten.AspNetIdentity;
using Microsoft.AspNetCore.Identity;

namespace ApiHost.Identity.Marten;

public static class MartenIdentityExtensions
{
    public static IdentityBuilder AddApplicationIdentity(this IServiceCollection services)
    {
        // Marten.AspNetIdentity's stores, with the user store extended (see ApplicationUserStore).
        var identity = services.AddIdentity<ApplicationUser, IdentityRole>()
            .AddUserStore<ApplicationUserStore>()
            .AddRoleStore<MartenRoleStore<IdentityRole>>();

        services.AddScoped<IRefreshTokenStore, MartenRefreshTokenStore>();

        return identity;
    }
}
