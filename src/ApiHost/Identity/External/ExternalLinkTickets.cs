using System.Security.Cryptography;
using ApiHost.Security;
using Microsoft.AspNetCore.DataProtection;

namespace ApiHost.Identity.External;

// Linking Google or GitHub from Settings means leaving the app for the provider in a full-page
// navigation, which can't carry the access token. So the signed-in client first asks for a
// ticket (POST /api/account/external-logins/link-ticket): the user's ID, encrypted and valid for
// five minutes, which it passes to /api/auth/external/{provider}?link=...
//
// The ticket only works in the browser that asked for it, which also gets a cookie that matches.
// Otherwise someone could send their own ticket's link to another person, whose Google or GitHub
// sign-in would then be linked to the sender's account.
public class ExternalLinkTickets(IDataProtectionProvider dataProtection)
{
    public const string CookieName = "external_link";

    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    private readonly ITimeLimitedDataProtector _protector =
        dataProtection.CreateProtector("ExternalLoginLink").ToTimeLimitedDataProtector();

    public string Create(string userId, HttpContext context)
    {
        var nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        SecureCookies.Write(context, CookieName, nonce, new CookieOptions
        {
            HttpOnly = true,
            Secure = SecureCookies.IsSecure(context),
            SameSite = SameSiteMode.Strict,
            Path = "/api/auth/external",
            MaxAge = Lifetime,
            IsEssential = true,
        });
        return _protector.Protect($"{nonce}:{userId}", Lifetime);
    }

    public string? ReadUserId(string ticket, HttpContext context)
    {
        try
        {
            var parts = _protector.Unprotect(ticket).Split(':', 2);
            return parts.Length == 2 && string.Equals(parts[0], SecureCookies.Read(context, CookieName), StringComparison.Ordinal)
                ? parts[1]
                : null;
        }
        catch (CryptographicException)
        {
            return null; // Tampered with, or expired.
        }
    }
}
