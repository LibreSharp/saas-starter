using ApiHost.Security;

namespace ApiHost.Identity;

// Where a client keeps its refresh token, chosen by the client on each request:
//
// - Browsers (the React client) send the X-Refresh-Token-Cookie: true header. Their refresh
//   token goes in an HttpOnly cookie that page scripts can't read, and never in a response body.
//   Every tab shares the one cookie, so any number of tabs, and reloads, stay signed in.
// - Everything else (mobile and desktop apps, scripts) sends no header and gets the refresh token
//   in the response body, to keep in the platform's secure storage (Keychain, Keystore) and send
//   back in the body of /api/auth/refresh.
//
// The cookie is only read when the header is sent. A cross-site page can't add a custom header to
// a request without a CORS preflight, which this API never allows, so the header is also what
// stops cross-site requests from using the cookie (CSRF), on top of SameSite=Strict.
//
// Its name is __Secure-refresh_token over HTTPS (Security/SecureCookies.cs).
public static class RefreshTokenCookie
{
    public const string Name = "refresh_token";
    public const string RequestHeader = "X-Refresh-Token-Cookie";

    // Sent to every /api request: refresh, logout and switching organisation read it. Nothing
    // else does, and every other endpoint needs the access token.
    public const string Path = "/api";

    public static bool IsRequested(HttpContext? context)
        => context is not null
            && string.Equals(context.Request.Headers[RequestHeader], "true", StringComparison.OrdinalIgnoreCase);

    // The refresh token a request presents: the one in its body if it has one (mobile apps, or
    // the browser swapping the token from an external login), otherwise the cookie, if the request
    // asks for cookies.
    public static string? Read(HttpContext context, string? fromBody)
        => !string.IsNullOrEmpty(fromBody) ? fromBody
            : IsRequested(context) ? SecureCookies.Read(context, Name)
            : null;

    public static void Write(HttpContext context, string refreshToken, DateTimeOffset expiresAtUtc)
        => SecureCookies.Write(context, Name, refreshToken, Options(context, expiresAtUtc));

    public static void Delete(HttpContext context)
        => SecureCookies.Delete(context, Name, Options(context, expiresAtUtc: null));

    private static CookieOptions Options(HttpContext context, DateTimeOffset? expiresAtUtc) => new()
    {
        HttpOnly = true,
        // Always over HTTPS, except plain-HTTP development (http://localhost).
        Secure = SecureCookies.IsSecure(context),
        SameSite = SameSiteMode.Strict,
        Path = Path,
        Expires = expiresAtUtc,
        IsEssential = true,
    };
}
