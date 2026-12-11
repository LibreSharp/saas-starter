using ApiHost.Identity;
using ApiHost.Identity.Email;
using ApiHost.Identity.External;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Wolverine;
using Wolverine.Http;

namespace ApiHost.Features.Auth;

// Sign-in with Google or GitHub for this single-page app:
// 1. The browser navigates (a full page load, not fetch) to /api/auth/external/{provider}, which
//    redirects to the provider.
// 2. The provider sends the browser back to the handler's callback (.../signin-google), which
//    signs into Identity's short-lived external cookie and redirects to /api/auth/external/callback.
// 3. The callback signs in or links the account (ExternalLoginService), clears the external
//    cookie, puts a refresh token in its HttpOnly cookie, and redirects to the client's
//    /external-login#signedIn page, which gets an access token at /api/auth/refresh. No token is
//    ever in a URL: a page that signed in with one would let anyone sign a visitor in to their own
//    account with a link. With two-factor authentication on, it sends a ticket instead, and the
//    client asks for a code (Identity/TwoFactor.cs).
public static class ExternalLoginEndpoints
{
    public const string CallbackPath = "/api/auth/external/callback";

    // link: a ticket from the link-ticket endpoint, to link the provider to that signed-in account.
    [EnableRateLimiting(AuthRateLimiting.Policy)]
    [WolverineGet("/api/auth/external/{provider}")]
    public static async Task<Results<ChallengeHttpResult, NotFound, RedirectHttpResult>> Start(
        string provider,
        string? link,
        SignInManager<ApplicationUser> signInManager,
        ExternalLinkTickets linkTickets,
        IConfiguration configuration,
        HttpContext httpContext)
    {
        var scheme = (await signInManager.GetExternalAuthenticationSchemesAsync())
            .FirstOrDefault(s => string.Equals(s.Name, provider, StringComparison.OrdinalIgnoreCase));
        if (scheme is null)
        {
            return TypedResults.NotFound();
        }

        string? linkUserId = null;
        if (link is not null)
        {
            linkUserId = linkTickets.ReadUserId(link, httpContext);
            if (linkUserId is null)
            {
                return ToClient(configuration, httpContext, "settings/security", ("error", "That link request expired. Please try again."));
            }
        }

        // The user ID (when linking) travels inside the protected external cookie, and Identity
        // checks it again in the callback.
        var properties = signInManager.ConfigureExternalAuthenticationProperties(scheme.Name, CallbackPath, linkUserId);
        return TypedResults.Challenge(properties, [scheme.Name]);
    }

    [WolverineGet(CallbackPath)]
    public static async Task<(RedirectHttpResult, OutgoingMessages)> Callback(
        HttpContext httpContext,
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager,
        ExternalLoginService externalLogins,
        TokenIssuer tokenIssuer,
        JwtTokenService tokenService,
        TwoFactorTickets twoFactorTickets,
        KnownDevices knownDevices,
        IConfiguration configuration,
        CancellationToken cancellationToken)
    {
        // Set by Start when linking to a signed-in account (Identity's "XsrfId" item).
        var external = await httpContext.AuthenticateAsync(IdentityConstants.ExternalScheme);
        string? linkUserId = null;
        external.Properties?.Items.TryGetValue("XsrfId", out linkUserId);

        var info = await signInManager.GetExternalLoginInfoAsync(linkUserId);
        await httpContext.SignOutAsync(IdentityConstants.ExternalScheme);
        if (info is null)
        {
            return (ToClient(configuration, httpContext, linkUserId is null ? "external-login" : "settings/security",
                ("error", "Signing in with that provider didn't work. Please try again.")), []);
        }

        var provider = info.ProviderDisplayName ?? info.LoginProvider;
        if (linkUserId is not null)
        {
            var user = await userManager.FindByIdAsync(linkUserId);
            var alreadyLinked = user is not null && (await userManager.GetLoginsAsync(user)).Any(l => l.LoginProvider == info.LoginProvider);
            var linkError = user is null ? "Your account no longer exists." : await externalLogins.LinkAsync(user, info);
            return linkError is null
                ? (ToClient(configuration, httpContext, "settings/security", ("linked", provider)),
                    alreadyLinked ? [] : [Linked(user!, provider, configuration, httpContext)])
                : (ToClient(configuration, httpContext, "settings/security", ("error", linkError)), []);
        }

        var result = await externalLogins.SignInAsync(info, cancellationToken);
        if (result.User is null)
        {
            return (ToClient(configuration, httpContext, "external-login", ("error", result.Error!)), []);
        }

        // Linked to an account that already had this email: tell its owner.
        OutgoingMessages messages = result.LinkedToExistingAccount ? [Linked(result.User, provider, configuration, httpContext)] : [];

        // With two-factor on, the client asks for a code and sends it with this ticket to
        // POST /api/auth/two-factor, as after a password (which checks the device).
        if (await userManager.GetTwoFactorEnabledAsync(result.User))
        {
            return (ToClient(configuration, httpContext, "external-login", ("twoFactorTicket", twoFactorTickets.Create(result.User))), messages);
        }

        // A new device gets an email (Identity/KnownDevices.cs), unless the account was just made.
        if (result.Created)
        {
            knownDevices.Remember(result.User, httpContext);
        }
        else if (knownDevices.SignedIn(result.User, httpContext) is { } newDevice)
        {
            messages.Add(newDevice);
        }

        // A full page load, so no X-Refresh-Token-Cookie header: the token comes back here, and
        // goes in the cookie.
        var tokens = await tokenIssuer.IssueAsync(result.User, cancellationToken);
        RefreshTokenCookie.Write(httpContext, tokens.RefreshToken!, tokenService.RefreshTokenExpiry(DateTimeOffset.UtcNow));
        return (ToClient(configuration, httpContext, "external-login", ("signedIn", "true")), messages);
    }

    private static SendSecurityNotice Linked(ApplicationUser user, string provider, IConfiguration configuration, HttpContext httpContext)
        => new(user.Id, SecurityChange.SignInLinked, ClientUrl.For(configuration, httpContext), provider);

    // A client page with values in the URL fragment (#name=value).
    private static RedirectHttpResult ToClient(IConfiguration configuration, HttpContext httpContext, string page, (string Name, string Value) value)
        => TypedResults.Redirect($"{ClientUrl.For(configuration, httpContext)}/{page}#{value.Name}={Uri.EscapeDataString(value.Value)}");
}
