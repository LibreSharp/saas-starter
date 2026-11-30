using ApiHost.Analytics;
using ApiHost.Storage;
using Microsoft.Extensions.Options;
#if (Identity)
using ApiHost.Pictures;
#endif

namespace ApiHost.Security;

public static class SecurityHeaders
{
    // Browser security headers on every response. The Content-Security-Policy only lets the page
    // load scripts, styles, images and connections (API calls, the SignalR WebSocket) from this
    // app's own origin, which blocks most injected-script attacks. Tags in Google Tag Manager get
    // their origins from Analytics:ConnectOrigins and Analytics:ScriptOrigins (docs/analytics.md);
    // for another third-party script or font, add its origin to the matching directive.
    // (In Development the page comes from the Vite dev server, so these don't affect it.)
    //
    // sources: other origins the page may load scripts or pictures from or connect to (file
    // storage, Google Tag Manager and its tags, and Gravatar); see ContentSources.For.
    //
    // scriptHashes: inline scripts to allow (by the base64 SHA-256 hash of their text), and no
    // others. The React app's HTML starts itself with a few inline scripts that the build writes,
    // so ClientAppHosting allows exactly those; 'unsafe-inline' would allow any.
    public static string ContentSecurityPolicy(ContentSources sources, IEnumerable<string> scriptHashes)
    {
        var images = string.Concat(sources.Images.Select(origin => $" {origin}"));
        var connections = string.Concat(sources.Connections.Select(origin => $" {origin}"));
        var scripts = string.Concat(sources.Scripts.Select(origin => $" {origin}"))
                      + string.Concat(scriptHashes.Select(hash => $" 'sha256-{hash}'"));
        return $"default-src 'self'; script-src 'self'{scripts}; style-src 'self'; img-src 'self' data:{images}; " +
               $"font-src 'self'; connect-src 'self'{connections}; object-src 'none'; base-uri 'none'; " +
               "form-action 'self'; frame-ancestors 'none'";
    }

    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app)
    {
        var contentSecurityPolicy = ContentSecurityPolicy(ContentSources.For(app.ApplicationServices), []);
        return app.Use(async (context, next) =>
        {
            var headers = context.Response.Headers;
            // The Development-only API reference (/scalar) runs its own inline setup script.
            if (!context.Request.Path.StartsWithSegments("/scalar", StringComparison.OrdinalIgnoreCase))
            {
                headers.ContentSecurityPolicy = contentSecurityPolicy;
            }
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
            // API responses hold people's data: browsers and proxies mustn't keep a copy, unless
            // the endpoint says otherwise (as signed file downloads do).
            if (context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase))
            {
                context.Response.OnStarting(() =>
                {
                    if (string.IsNullOrEmpty(context.Response.Headers.CacheControl))
                    {
                        context.Response.Headers.CacheControl = "no-store";
                    }

                    return Task.CompletedTask;
                });
            }

            await next(context);
        });
    }
}

// Origins outside the app that the page may use: where file storage's signed URLs point (S3 or
// Azure; local disk is the app itself), so the browser may upload to it and show pictures from it;
// Google Tag Manager and the origins its tags use, when Analytics:GoogleTagManagerId is set; and
// Gravatar's pictures when Pictures:Gravatar is on.
public record ContentSources(IReadOnlyList<string> Scripts, IReadOnlyList<string> Images, IReadOnlyList<string> Connections)
{
    public static ContentSources For(IServiceProvider services)
    {
        var storage = services.GetRequiredService<IFileStorage>().Origin;
        var analytics = services.GetRequiredService<IOptions<AnalyticsOptions>>().Value;
        List<string> scripts = [.. analytics.Scripts];
        List<string> images = storage is null ? [.. analytics.Connections] : [storage, .. analytics.Connections];
        List<string> connections = [.. images];
#if (Identity)
        if (services.GetRequiredService<IOptions<PictureOptions>>().Value.Gravatar)
        {
            images.Add(PictureFiles.GravatarOrigin);
        }
#endif
        return new ContentSources(scripts, images, connections);
    }
}
