using ApiHost.Identity.Email;
using ApiHost.Security;
using Microsoft.AspNetCore.DataProtection;

namespace ApiHost.Identity;

// "A new sign-in to your account": emailed when someone signs in on a device that hasn't signed in
// to that account before, so a stranger with the password doesn't go unnoticed.
//
// A device is known when it has this app's known-device cookie naming the account: set at every
// sign-in and at registration, kept for a year, and encrypted, so it can't be made up. The
// User-Agent isn't enough: every computer with the same browser version sends the same one. Apps
// that don't keep cookies get an email each time they sign in, which is rarely, as refresh tokens
// keep them signed in.
public class KnownDevices(IDataProtectionProvider dataProtection, IConfiguration configuration)
{
    // __Secure-known_device over HTTPS (Security/SecureCookies.cs).
    public const string CookieName = "known_device";

    // Sent to sign-in and registration only (/api/auth/...).
    public const string CookiePath = "/api/auth";

    // The most accounts one browser remembers (people sharing a computer, or testing).
    private const int MaxAccounts = 10;

    private readonly IDataProtector _protector = dataProtection.CreateProtector("KnownDevices");

    // Call after a sign-in succeeds and before its tokens are issued: the email to send if the
    // device is new to this account, or null. Either way, the device is known from now on.
    public SendSecurityNotice? SignedIn(ApplicationUser user, HttpContext httpContext)
    {
        var known = Remembered(httpContext).Contains(user.Id, StringComparer.Ordinal);
        Remember(user, httpContext);
        return known
            ? null
            : new SendSecurityNotice(user.Id, SecurityChange.NewSignIn, ClientUrl.For(configuration, httpContext), DeviceDescription.Describe(UserAgentOf(httpContext)));
    }

    // Where the account was just made (registering, accepting an invitation, or signing up with
    // Google or GitHub): no email, as there's nothing to warn about.
    public void Remember(ApplicationUser user, HttpContext httpContext)
    {
        var accounts = Remembered(httpContext).Where(id => !string.Equals(id, user.Id, StringComparison.Ordinal)).Prepend(user.Id).Take(MaxAccounts);
        SecureCookies.Write(httpContext, CookieName, _protector.Protect(string.Join('\n', accounts)), new CookieOptions
        {
            HttpOnly = true,
            Secure = SecureCookies.IsSecure(httpContext),
            // Lax, not Strict: Google and GitHub send the browser back to sign in from their site.
            SameSite = SameSiteMode.Lax,
            Path = CookiePath,
            Expires = DateTimeOffset.UtcNow.AddYears(1),
            IsEssential = true,
        });
    }

    private string[] Remembered(HttpContext httpContext)
    {
        var cookie = SecureCookies.Read(httpContext, CookieName);
        if (string.IsNullOrEmpty(cookie))
        {
            return [];
        }

        try
        {
            return _protector.Unprotect(cookie).Split('\n');
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return []; // Tampered with, or from before the keys were replaced.
        }
    }

    // The User-Agent as sessions store it (TokenIssuer).
    public static string? UserAgentOf(HttpContext? httpContext)
    {
        var userAgent = httpContext?.Request.Headers.UserAgent.ToString();
        return string.IsNullOrWhiteSpace(userAgent) ? null : userAgent[..Math.Min(userAgent.Length, RefreshToken.MaxUserAgentLength)];
    }
}
