using ApiHost.Localization;
using Microsoft.AspNetCore.Authorization;

namespace ApiHost.Identity;

// With Accounts:RequireTwoFactor on, someone whose account isn't protected by two-factor
// authentication can sign in, but only to set it up: their access token says so (SetupClaim), and
// every endpoint that needs a login answers 403, apart from those for their own account and for
// signing in and out. The token they get after setting it up has no such claim.
//
// API keys and connected apps made before the setting was turned on keep working.
public static class RequiredTwoFactor
{
    // The browser client reads it too (lib/api/authTokens.ts).
    public const string SetupClaim = "mfa_setup";

    // After UseAuthorization.
    public static void UseRequiredTwoFactor(this IApplicationBuilder app)
        => app.Use(async (context, next) =>
        {
            if (context.User.HasClaim(SetupClaim, "true") && NeedsFullAccount(context))
            {
                await Results.Problem(
                    statusCode: StatusCodes.Status403Forbidden,
                    title: Texts.T("Set up two-factor authentication"),
                    detail: Texts.T("This app requires two-factor authentication. Turn it on in Settings to continue."))
                    .ExecuteAsync(context);
                return;
            }

            await next(context);
        });

    private static bool NeedsFullAccount(HttpContext context)
        => context.GetEndpoint()?.Metadata.GetMetadata<IAuthorizeData>() is not null
           && !context.Request.Path.StartsWithSegments("/api/account", StringComparison.OrdinalIgnoreCase)
           && !context.Request.Path.StartsWithSegments("/api/auth", StringComparison.OrdinalIgnoreCase);
}
