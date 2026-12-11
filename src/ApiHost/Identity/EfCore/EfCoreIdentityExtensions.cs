using ApiHost.Data.EfCore;
using Microsoft.AspNetCore.Identity;

namespace ApiHost.Identity.EfCore;

public static class EfCoreIdentityExtensions
{
    public static IdentityBuilder AddApplicationIdentity(this IServiceCollection services)
    {
        var identity = services.AddIdentity<ApplicationUser, IdentityRole>()
            .AddEntityFrameworkStores<AppDbContext>();

        services.AddScoped<IRefreshTokenStore, EfCoreRefreshTokenStore>();

        return identity;
    }
}
