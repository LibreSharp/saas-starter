using Alba;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ApiHost.Tests;

[Collection("api")]
public class SecurityHeadersTests
{
    private readonly AppFixture _fixture;

    public SecurityHeadersTests(AppFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task responses_carry_browser_security_headers()
    {
        var result = await _fixture.Host.Scenario(s =>
        {
            s.Get.Url("/health/live");
            s.StatusCodeShouldBeOk();
        });

        var headers = result.Context.Response.Headers;
        Assert.Contains("default-src 'self'", headers.ContentSecurityPolicy.ToString());
        Assert.Contains("frame-ancestors 'none'", headers.ContentSecurityPolicy.ToString());
        Assert.Equal("nosniff", headers.XContentTypeOptions.ToString());
        Assert.Equal("DENY", headers.XFrameOptions.ToString());
        Assert.Contains("object-src 'none'", headers.ContentSecurityPolicy.ToString());
        Assert.Contains("base-uri 'none'", headers.ContentSecurityPolicy.ToString());
    }

    [Fact]
    public async Task api_responses_are_not_kept_by_browsers_or_proxies()
    {
        var result = await _fixture.Host.Scenario(s =>
        {
            s.Get.Url("/api/no-such-endpoint");
            s.StatusCodeShouldBe(404);
        });

        Assert.Equal("no-store", result.Context.Response.Headers.CacheControl.ToString());
    }

    [Fact]
    public void browsers_are_told_to_use_https_for_a_year_including_subdomains()
    {
        var hsts = _fixture.Host.Services.GetRequiredService<IOptions<HstsOptions>>().Value;

        Assert.True(hsts.MaxAge >= TimeSpan.FromDays(365));
        Assert.True(hsts.IncludeSubDomains);
    }
}
