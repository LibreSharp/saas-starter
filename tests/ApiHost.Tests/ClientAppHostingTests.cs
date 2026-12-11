using System.Net;
using System.Runtime.CompilerServices;
using ApiHost.ClientApp;
using ApiHost.Storage;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace ApiHost.Tests;

// How the published app serves the React app (MapClientApp) next to pages an app or library maps
// itself, such as server-rendered public pages: theirs keep their paths and status codes, and
// ISitemapSource adds them to sitemap.xml. A small app of its own, with a wwwroot like the
// client's build writes; the real one is checked end to end (tests/e2e/specs/seo.spec.ts).
public sealed class ClientAppHostingTests : IAsyncLifetime
{
    private readonly string _webRoot = Path.Combine(Path.GetTempPath(), $"client-app-{Guid.NewGuid():N}");
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    private sealed class NoStorage : IFileStorage
    {
        public string? Origin => null;
        public Task<SignedUpload> CreateUploadUrlAsync(string key, string contentType, TimeSpan lifetime, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<string> CreateDownloadUrlAsync(string key, string fileName, TimeSpan lifetime, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task SaveAsync(string key, Stream content, string contentType, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task MoveAsync(string sourceKey, string destinationKey, string contentType, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<StoredFile?> GetInfoAsync(string key, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task DeleteAsync(string key, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task DeleteAllAsync(string prefix, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    // Public listings, as a library's server-rendered pages might be.
    private sealed class Listings : ISitemapSource
    {
        public async IAsyncEnumerable<string> PathsAsync([EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await Task.Yield();
            yield return "/listings/1";
            yield return "/listings/2";
        }
    }

    public async ValueTask InitializeAsync()
    {
        Directory.CreateDirectory(_webRoot);
        await File.WriteAllTextAsync(Path.Combine(_webRoot, "client-routes.json"),
            """[{ "path": "/", "index": true }, { "path": "/blog/hello", "index": true, "lastModified": "2026-12-10" }, { "path": "/todos", "index": false }]""");
        await File.WriteAllTextAsync(Path.Combine(_webRoot, "client-content.json"),
            """[{ "path": "/blog", "title": "Hairy Notes: Blog", "description": "News & notes.", "entries": [{ "path": "/blog/hello", "title": "Hello <world>", "description": "The first post.", "date": "2026-12-10", "author": "Wayne" }] }]""");
        await File.WriteAllTextAsync(Path.Combine(_webRoot, "index.html"), "<html><body>The React app</body></html>");
        // A pre-rendered page: the build leaves a placeholder where the site's address goes.
        Directory.CreateDirectory(Path.Combine(_webRoot, "blog", "hello"));
        await File.WriteAllTextAsync(Path.Combine(_webRoot, "blog", "hello", "index.html"),
            "<html><head><link rel=\"canonical\" href=\"__SITE_URL__/blog/hello\"/></head><body>Hello post</body></html>");

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = "Production",
            WebRootPath = _webRoot,
        });
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<IFileStorage, NoStorage>();
        builder.Services.AddScoped<ISitemapSource, Listings>();
        _app = builder.Build();

        // The app's own page: found, or a real 404 of its own.
        _app.MapGet("/listings/{id:int}", (int id) => id == 1
            ? Results.Content("<html><body>Listing 1</body></html>", "text/html")
            : Results.NotFound("No such listing"));
        _app.MapClientApp();

        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
        Directory.Delete(_webRoot, recursive: true);
    }

    [Fact]
    public async Task a_page_the_app_maps_keeps_its_path_and_status_code()
    {
        var found = await _client.GetAsync("/listings/1", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        Assert.Contains("Listing 1", await found.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        var missing = await _client.GetAsync("/listings/2", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Contains("No such listing", await missing.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task the_react_app_still_serves_its_own_pages_and_a_404_for_the_rest()
    {
        var page = await _client.GetAsync("/todos", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Contains("The React app", await page.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        var unknown = await _client.GetAsync("/no-such-page", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Contains("The React app", await unknown.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task pages_answer_only_get_and_head()
    {
        using var trace = new HttpRequestMessage(HttpMethod.Trace, "/todos");
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await _client.SendAsync(trace, TestContext.Current.CancellationToken)).StatusCode);

        using var post = new HttpRequestMessage(HttpMethod.Post, "/no-such-page");
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await _client.SendAsync(post, TestContext.Current.CancellationToken)).StatusCode);

        using var head = new HttpRequestMessage(HttpMethod.Head, "/todos");
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(head, TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task the_sitemap_lists_the_react_apps_public_pages_then_the_others()
    {
        var sitemap = await _client.GetStringAsync("/sitemap.xml", TestContext.Current.CancellationToken);

        Assert.Contains("<loc>http://localhost/</loc>", sitemap);
        Assert.DoesNotContain("/todos", sitemap);
        Assert.Contains("<loc>http://localhost/listings/1</loc>", sitemap);
        Assert.Contains("<loc>http://localhost/listings/2</loc>", sitemap);
    }

    [Fact]
    public async Task the_sitemap_gives_a_content_pages_last_modified_date()
    {
        var sitemap = await _client.GetStringAsync("/sitemap.xml", TestContext.Current.CancellationToken);

        Assert.Contains("<loc>http://localhost/blog/hello</loc><lastmod>2026-12-10</lastmod>", sitemap);
        Assert.Contains("<loc>http://localhost/</loc></url>", sitemap);
    }

    [Fact]
    public async Task a_pre_rendered_page_gets_the_sites_full_address()
    {
        var html = await _client.GetStringAsync("/blog/hello", TestContext.Current.CancellationToken);

        Assert.Contains("<link rel=\"canonical\" href=\"http://localhost/blog/hello\"/>", html);
        Assert.DoesNotContain("__SITE_URL__", html);
    }

    [Fact]
    public async Task a_section_has_an_rss_feed_with_escaped_text()
    {
        var response = await _client.GetAsync("/blog/feed.xml", TestContext.Current.CancellationToken);
        var feed = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/rss+xml", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("<title>Hairy Notes: Blog</title>", feed);
        Assert.Contains("<link>http://localhost/blog/hello</link>", feed);
        Assert.Contains("<title>Hello &lt;world&gt;</title>", feed);
        Assert.Contains("<pubDate>Thu, 10 Dec 2026 00:00:00 GMT</pubDate>", feed);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/news/feed.xml", TestContext.Current.CancellationToken)).StatusCode);
    }
}
