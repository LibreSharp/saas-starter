namespace ApiHost.Security;

// The app's own cookies are sent over HTTPS only (Secure) and their names start with __Secure-,
// which browsers only accept from an HTTPS page with the Secure attribute, so a page on plain HTTP
// (or a man in the middle) can't set or overwrite them. Plain-HTTP development (http://localhost)
// can't use either, so there the cookies are neither Secure nor prefixed.
//
// Not __Host-, the stricter prefix: it requires Path=/, and the refresh token's cookie is kept to
// /api so it isn't sent with every page, script and picture (see RefreshTokenCookie).
public static class SecureCookies
{
    public const string Prefix = "__Secure-";

    public static bool IsSecure(HttpContext context)
        => context.Request.IsHttps || !context.RequestServices.GetRequiredService<IHostEnvironment>().IsDevelopment();

    // The name to set a cookie by on this request.
    public static string NameFor(HttpContext context, string name)
        => IsSecure(context) ? Prefix + name : name;

    // The cookie's value, under either name: unprefixed in plain-HTTP development, and as apps
    // before v0.10.0 set it (accepted until v0.11.0, so an upgrade doesn't sign everyone out).
    public static string? Read(HttpContext context, string name)
    {
        var cookies = context.Request.Cookies;
        var value = cookies[Prefix + name];
        return string.IsNullOrEmpty(value) ? cookies[name] : value;
    }

    // Sets the cookie, and deletes one left under the old, unprefixed name.
    public static void Write(HttpContext context, string name, string value, CookieOptions options)
    {
        var current = NameFor(context, name);
        context.Response.Cookies.Append(current, value, options);
        if (!string.Equals(current, name, StringComparison.Ordinal) && context.Request.Cookies.ContainsKey(name))
        {
            context.Response.Cookies.Delete(name, options);
        }
    }

    public static void Delete(HttpContext context, string name, CookieOptions options)
    {
        context.Response.Cookies.Delete(NameFor(context, name), options);
        if (context.Request.Cookies.ContainsKey(name))
        {
            context.Response.Cookies.Delete(name, options);
        }
    }
}
