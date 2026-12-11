using System.Net;
using ApiHost.Realtime;

namespace ApiHost.Tests;

// The SignalR hub only takes connections from the app's own pages (Realtime/HubOriginCheck.cs).
[Collection("api")]
public class HubOriginTests(AppFixture fixture)
{
    [Theory]
    [InlineData("https://app.example.com", "app.example.com", null, false, true)]
    [InlineData("https://app.example.com", "app.example.com:443", null, false, true)]
    [InlineData("https://app.example.com", "api.internal:8080", "https://app.example.com", false, true)]
    [InlineData("https://evil.example.com", "app.example.com", "https://app.example.com", false, false)]
    [InlineData("null", "app.example.com", null, false, false)]
    [InlineData("http://localhost:5173", "localhost:5133", null, true, true)]
    [InlineData("http://localhost:5173", "app.example.com", null, false, false)]
    public void only_the_apps_own_pages_are_allowed(string origin, string host, string? clientUrl, bool development, bool allowed)
        => Assert.Equal(allowed, HubOriginCheck.IsAllowed(origin, host, clientUrl, development));

    [Fact]
    public async Task another_sites_page_is_refused_before_signing_in_is_looked_at()
        => await fixture.Host.Scenario(s =>
        {
            s.Post.Url("/api/hub/negotiate");
            s.WithRequestHeader("Origin", "https://evil.example.com");
            s.StatusCodeShouldBe(HttpStatusCode.Forbidden);
        });
}
