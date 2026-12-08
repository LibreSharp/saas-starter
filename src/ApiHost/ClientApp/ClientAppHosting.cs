using System.Globalization;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ApiHost.Security;
using Microsoft.Extensions.FileProviders;

namespace ApiHost.ClientApp;

// Public pages outside the React app (such as server-rendered Razor pages an app or library maps),
// for sitemap.xml: their paths, such as "/listings/42", after the React app's public pages.
// Register one with services.AddScoped<ISitemapSource, ...>(). A page the app maps itself (MapGet,
// Razor components, ...) takes its path ahead of the React app's fallback below, with its own
// status code; it can set its own Content-Security-Policy header if it needs a different one.
public interface ISitemapSource
{
    IAsyncEnumerable<string> PathsAsync(CancellationToken cancellationToken);
}

// A page of the React app, from wwwroot/client-routes.json, which the client's build writes from
// src/Client/src/pages.ts. Index: public, so the build pre-rendered it and sitemap.xml lists it.
// LastModified (a date, for a content page) goes in sitemap.xml.
public record ClientRoute(string Path, bool Index, string? LastModified = null);

// A section of content pages (the Markdown files in src/Client/content), from wwwroot/client-content.json,
// for its RSS feed at /<section>/feed.xml.
internal sealed record ContentSection(string Path, string Title, string Description, List<ContentItem> Entries);

internal sealed record ContentItem(string Path, string Title, string Description, string Date, string? Author);

// An HTML file of the React app, with the Content-Security-Policy that allows its inline scripts.
// Html is set when the page has the placeholder for the site's address (see below).
internal sealed record HtmlPage(IFileInfo File, string ContentSecurityPolicy, string? Html = null);

// Production only: serves the React app that `dotnet publish` builds into wwwroot. (In
// Development the Vite dev server serves it.)
public static partial class ClientAppHosting
{
    public static void MapClientApp(this WebApplication app)
    {
        var webRoot = app.Environment.WebRootFileProvider;
        var routes = ReadRoutes(webRoot, app.Logger);
        var sources = ContentSources.For(app.Services);

        // Vite puts a content hash in every file name under /assets, so browsers and CDNs can cache
        // those for a year. (MapStaticAssets would only serve files known at build time, and the
        // client is copied in later, during publish.)
        app.UseStaticFiles(new StaticFileOptions
        {
            OnPrepareResponse = context =>
            {
                if (context.Context.Request.Path.StartsWithSegments("/assets", StringComparison.OrdinalIgnoreCase))
                {
                    context.Context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
                }
            },
        });

        var configuredUrl = app.Configuration["App:ClientUrl"]?.TrimEnd('/');
        app.MapSearchEngineFiles(routes, ReadContent(webRoot, app.Logger), configuredUrl);

        // Unknown API paths get a 404 (as ProblemDetails), never the app's HTML.
        app.MapFallback("/api/{**path}", () => Results.NotFound());

        // Every other path gets the app's HTML, so client-side routes such as /login load directly:
        // the page's own HTML if the build pre-rendered it (the public pages, such as /), otherwise
        // the fallback page that starts the app. Paths that aren't pages get the fallback with
        // status 404 (the app shows its not-found page), so search engines don't index them as
        // duplicate pages. Browsers revalidate the HTML on every visit (no-cache), so a new
        // deployment is picked up straight away; see docs/how-to/put-cloudflare-in-front.md for
        // caching the public pages at a CDN.
        var fallback = ReadPage(webRoot.GetFileInfo("__spa-fallback.html") is { Exists: true } spaFallback
            ? spaFallback
            : webRoot.GetFileInfo("index.html"), sources);
        var prerendered = routes
            .Select(route => (route.Path, File: PrerenderedFile(webRoot, route.Path)))
            .Where(page => page.File is not null)
            .ToDictionary(page => page.Path, page => ReadPage(page.File!, sources), StringComparer.Ordinal);
        app.MapFallback(async context =>
        {
            var route = routes.FirstOrDefault(r => Matches(r.Path, context.Request.Path));
            var page = route is not null && prerendered.TryGetValue(route.Path, out var own) ? own : fallback;
            context.Response.StatusCode = routes.Count == 0 || route is not null
                ? StatusCodes.Status200OK
                : StatusCodes.Status404NotFound;
            context.Response.ContentType = "text/html; charset=utf-8";
            context.Response.Headers.CacheControl = "no-cache";
            await SendPageAsync(context, page, configuredUrl);
        })
        // Pages are only read: other methods (POST, TRACE...) answer 405.
        .WithMetadata(new HttpMethodMetadata([HttpMethods.Get, HttpMethods.Head]));
    }

    private static async Task SendPageAsync(HttpContext context, HtmlPage page, string? configuredUrl)
    {
        context.Response.Headers.ContentSecurityPolicy = page.ContentSecurityPolicy;
        if (page.Html is null)
        {
            await context.Response.SendFileAsync(page.File, context.RequestAborted);
            return;
        }

        // The canonical address and structured data need the site's full address, which the build
        // doesn't know: it wrote a placeholder (src/Client/src/lib/site.ts).
        await context.Response.WriteAsync(page.Html.Replace(SitePlaceholder, BaseUrl(configuredUrl, context), StringComparison.Ordinal), context.RequestAborted);
    }

    private const string SitePlaceholder = "__SITE_URL__";

    private static List<ContentSection> ReadContent(IFileProvider webRoot, ILogger logger)
    {
        var file = webRoot.GetFileInfo("client-content.json");
        if (!file.Exists)
        {
            return [];
        }

        try
        {
            using var stream = file.CreateReadStream();
            return JsonSerializer.Deserialize<List<ContentSection>>(stream, JsonSerializerOptions.Web) ?? [];
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "wwwroot/client-content.json can't be read: no RSS feeds");
            return [];
        }
    }

    private static List<ClientRoute> ReadRoutes(IFileProvider webRoot, ILogger logger)
    {
        var file = webRoot.GetFileInfo("client-routes.json");
        if (!file.Exists)
        {
            logger.LogWarning("wwwroot/client-routes.json is missing: every path will get the app with status 200");
            return [];
        }

        using var stream = file.CreateReadStream();
        return JsonSerializer.Deserialize<List<ClientRoute>>(stream, JsonSerializerOptions.Web) ?? [];
    }

    // robots.txt and sitemap.xml, with the app's public address (App:ClientUrl) if it's set,
    // otherwise the address the visitor used.
    private static void MapSearchEngineFiles(this WebApplication app, List<ClientRoute> routes, List<ContentSection> content, string? configured)
    {
        string SiteUrl(HttpContext context) => BaseUrl(configured, context);

        // For search engines: everything may be crawled except the API, so crawlers can see the
        // noindex tag on private pages (a page blocked here could still be listed, without it).
        app.MapGet("/robots.txt", (HttpContext context) => Results.Text(
            $"User-agent: *\nDisallow: /api/\n\nSitemap: {SiteUrl(context)}/sitemap.xml\n", "text/plain"));

        // The React app's public pages, then any other public pages (ISitemapSource).
        app.MapGet("/sitemap.xml", async (HttpContext context, IEnumerable<ISitemapSource> sources, CancellationToken cancellationToken) =>
        {
            var xml = new StringBuilder("""<?xml version="1.0" encoding="UTF-8"?>""").Append('\n')
                .Append("""<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">""").Append('\n');
            void Add(string path, string? lastModified = null)
            {
                xml.Append("  <url><loc>").Append(SecurityElement.Escape(SiteUrl(context) + path)).Append("</loc>");
                if (lastModified is not null)
                {
                    xml.Append("<lastmod>").Append(SecurityElement.Escape(lastModified)).Append("</lastmod>");
                }

                xml.Append("</url>\n");
            }

            foreach (var route in routes.Where(r => r.Index))
            {
                Add(route.Path, route.LastModified);
            }
            foreach (var source in sources)
            {
                await foreach (var path in source.PathsAsync(cancellationToken))
                {
                    Add(path);
                }
            }

            return Results.Text(xml.Append("</urlset>\n").ToString(), "application/xml");
        });

        // An RSS feed for each section of content pages (the blog's is /blog/feed.xml).
        app.MapGet("/{section}/feed.xml", (string section, HttpContext context) =>
        {
            var found = content.FirstOrDefault(c => string.Equals(c.Path, "/" + section, StringComparison.OrdinalIgnoreCase));
            return found is null ? Results.NotFound() : Results.Text(Feed(found, SiteUrl(context)), "application/rss+xml");
        });
    }

    private static string Feed(ContentSection section, string baseUrl)
    {
        static string E(string? text) => SecurityElement.Escape(text) ?? "";
        var xml = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n")
            .Append("<rss version=\"2.0\" xmlns:atom=\"http://www.w3.org/2005/Atom\">\n<channel>\n")
            .Append("  <title>").Append(E(section.Title)).Append("</title>\n")
            .Append("  <link>").Append(E(baseUrl + section.Path)).Append("</link>\n")
            .Append("  <description>").Append(E(section.Description)).Append("</description>\n")
            .Append("  <atom:link href=\"").Append(E(baseUrl + section.Path + "/feed.xml")).Append("\" rel=\"self\" type=\"application/rss+xml\"/>\n");
        foreach (var item in section.Entries)
        {
            xml.Append("  <item>\n")
                .Append("    <title>").Append(E(item.Title)).Append("</title>\n")
                .Append("    <link>").Append(E(baseUrl + item.Path)).Append("</link>\n")
                .Append("    <guid isPermaLink=\"true\">").Append(E(baseUrl + item.Path)).Append("</guid>\n")
                .Append("    <description>").Append(E(item.Description)).Append("</description>\n");
            if (DateTime.TryParse(item.Date, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var date))
            {
                xml.Append("    <pubDate>").Append(date.ToString("R", CultureInfo.InvariantCulture)).Append("</pubDate>\n");
            }

            if (!string.IsNullOrWhiteSpace(item.Author))
            {
                xml.Append("    <dc:creator xmlns:dc=\"http://purl.org/dc/elements/1.1/\">").Append(E(item.Author)).Append("</dc:creator>\n");
            }

            xml.Append("  </item>\n");
        }

        return xml.Append("</channel>\n</rss>\n").ToString();
    }

    // Hashes the page's inline scripts once, at startup: the files don't change while the app runs.
    private static HtmlPage ReadPage(IFileInfo file, ContentSources sources)
    {
        if (!file.Exists)
        {
            return new HtmlPage(file, SecurityHeaders.ContentSecurityPolicy(sources, []));
        }

        using var reader = new StreamReader(file.CreateReadStream(), Encoding.UTF8);
        var html = reader.ReadToEnd();
        var hashes = InlineScript().Matches(html)
            .Where(match => !match.Groups["attributes"].Value.Contains("src=", StringComparison.OrdinalIgnoreCase))
            .Select(match => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(match.Groups["code"].Value))))
            .Distinct(StringComparer.Ordinal);
        return new HtmlPage(file, SecurityHeaders.ContentSecurityPolicy(sources, hashes), html.Contains(SitePlaceholder, StringComparison.Ordinal) ? html : null);
    }

    [GeneratedRegex("<script(?<attributes>[^>]*)>(?<code>.*?)</script>", RegexOptions.Singleline | RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex InlineScript();

    // The build writes a pre-rendered page to index.html (for /) or <path>/index.html.
    private static IFileInfo? PrerenderedFile(IFileProvider webRoot, string routePath)
    {
        if (routePath.Contains(':', StringComparison.Ordinal))
        {
            return null;
        }

        var file = webRoot.GetFileInfo(routePath == "/" ? "index.html" : $"{routePath.Trim('/')}/index.html");
        return file.Exists ? file : null;
    }

    // "/todos" matches "/todos" and "/todos/"; a ":name" segment matches any one segment.
    private static bool Matches(string routePath, PathString requestPath)
    {
        var route = routePath.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        var request = (requestPath.Value ?? "/").Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        return route.Length == request.Length
               && route.Zip(request).All(pair => pair.First.StartsWith(':') || string.Equals(pair.First, pair.Second, StringComparison.OrdinalIgnoreCase));
    }

    // The app's public address (App:ClientUrl) if it's set, otherwise the address the visitor used.
    private static string BaseUrl(string? configured, HttpContext context) => configured ?? RequestBaseUrl(context);

    // The address the visitor used (behind a proxy, with ASPNETCORE_FORWARDEDHEADERS_ENABLED).
    // Its host comes from the request, so it's only used when App:ClientUrl isn't set.
    private static string RequestBaseUrl(HttpContext context)
        => $"{context.Request.Scheme}://{context.Request.Host}{context.Request.PathBase}";
}
