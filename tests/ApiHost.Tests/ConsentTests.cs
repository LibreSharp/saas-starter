#if (Identity)
using System.Net;
using ApiHost.Features.Account;
using ApiHost.Identity;
using Wolverine.Tracking;
#endif
using Alba;
using ApiHost.Analytics;
using ApiHost.Features.Consent;
using ApiHost.Security;
using ApiHost.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ApiHost.Tests;

// Google Tag Manager and cookie consent (Analytics/AnalyticsOptions.cs). The test app has no Tag
// Manager ID, as a new app doesn't.
[Collection("api")]
public class ConsentTests(AppFixture fixture)
{
    [Fact]
    public async Task analytics_is_off_until_a_tag_manager_id_is_set()
    {
        var options = (await fixture.Host.Scenario(s => s.Get.Url("/api/consent/options"))).ReadAsJson<ConsentOptionsResponse>()!;
        var response = await fixture.Host.Scenario(s => s.Get.Url("/health/live"));

        // No ID: the client shows no banner and loads nothing.
        Assert.Null(options.GoogleTagManagerId);
        Assert.Equal(1, options.Version);
        Assert.DoesNotContain(AnalyticsOptions.GoogleTagManagerOrigin, response.Context.Response.Headers.ContentSecurityPolicy.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void with_tag_manager_on_the_page_may_load_it_and_the_origins_its_tags_use()
    {
        var sources = SourcesWith(new AnalyticsOptions
        {
            GoogleTagManagerId = "GTM-ABC1234",
            ConnectOrigins = ["https://*.google-analytics.com", "https://*.google.com"],
            ScriptOrigins = ["https://www.datadoghq-browser-agent.com"],
        });
        var policy = SecurityHeaders.ContentSecurityPolicy(sources, []);

        // Data and pixels may go to the broad origins, but scripts only come from the narrow ones.
        Assert.Contains("script-src 'self' https://www.googletagmanager.com https://www.datadoghq-browser-agent.com;", policy, StringComparison.Ordinal);
        Assert.Contains("connect-src 'self' https://www.googletagmanager.com https://*.google-analytics.com https://*.google.com;", policy, StringComparison.Ordinal);
        Assert.Contains("img-src 'self' data: https://www.googletagmanager.com https://*.google-analytics.com https://*.google.com;", policy, StringComparison.Ordinal);
    }

    [Fact]
    public void the_extra_origins_are_ignored_while_tag_manager_is_off()
    {
        var sources = SourcesWith(new AnalyticsOptions { ConnectOrigins = ["https://*.google-analytics.com"], ScriptOrigins = ["https://cdn.example.com"] });

        Assert.Empty(sources.Scripts);
        Assert.Empty(sources.Connections);
    }

    [Theory]
    [InlineData("GTM-ABC1234", null)]
    [InlineData("G-ABC1234", "GoogleTagManagerId")]
    [InlineData("GTM-ABC1234; script-src *", "GoogleTagManagerId")]
    public void the_tag_manager_id_is_checked_at_startup(string id, string? problem)
        => AssertProblem(new AnalyticsOptions { GoogleTagManagerId = id }, problem);

    [Theory]
    [InlineData("https://*.google-analytics.com", null)]
    [InlineData("https://browser-intake-datadoghq.eu", null)]
    [InlineData("http://insecure.example.com", "ConnectOrigins")]
    [InlineData("https://example.com/path", "ConnectOrigins")]
    [InlineData("https://example.com 'unsafe-inline'", "ConnectOrigins")]
    [InlineData("*", "ConnectOrigins")]
    public void extra_origins_must_be_plain_https_origins(string origin, string? problem)
    {
        AssertProblem(new AnalyticsOptions { GoogleTagManagerId = "GTM-ABC1234", ConnectOrigins = [origin] }, problem);
        AssertProblem(new AnalyticsOptions { GoogleTagManagerId = "GTM-ABC1234", ScriptOrigins = [origin] }, problem?.Replace("Connect", "Script", StringComparison.Ordinal));
    }

    [Fact]
    public void the_consent_version_starts_at_one()
        => AssertProblem(new AnalyticsOptions { ConsentVersion = 0 }, "ConsentVersion");

    private static void AssertProblem(AnalyticsOptions options, string? problem)
    {
        var problems = AnalyticsOptions.Problems(options).ToList();
        if (problem is null)
        {
            Assert.Empty(problems);
        }
        else
        {
            Assert.Contains(problems, p => p.Contains(problem, StringComparison.Ordinal));
        }
    }

    private ContentSources SourcesWith(AnalyticsOptions analytics)
    {
        var services = new ServiceCollection()
            .AddSingleton(fixture.Host.Services.GetRequiredService<IFileStorage>())
            .AddSingleton(Options.Create(analytics))
#if (Identity)
            .AddSingleton(Options.Create(new ApiHost.Pictures.PictureOptions()))
#endif
            .BuildServiceProvider();
        return ContentSources.For(services);
    }
#if (Identity)

    [Fact]
    public async Task a_signed_in_persons_choices_are_saved_with_their_account()
    {
        var token = await fixture.CreateUserAndGetAccessTokenAsync();
        Assert.Null((await PreferencesAsync(token)).Consent);

        var saved = await SaveAsync(token, new SaveConsentRequest(1, Analytics: true, Marketing: false), HttpStatusCode.OK);
        Assert.NotNull(saved);

        var consent = (await PreferencesAsync(token)).Consent!;
        Assert.Equal(1, consent.Version);
        Assert.True(consent.Analytics);
        Assert.False(consent.Marketing);
        Assert.True(consent.GivenAt > DateTimeOffset.UtcNow.AddMinutes(-1));

        // Changing their mind replaces the choices.
        await SaveAsync(token, new SaveConsentRequest(1, Analytics: false, Marketing: false), HttpStatusCode.OK);
        Assert.False((await PreferencesAsync(token)).Consent!.Analytics);
    }

    [Fact]
    public async Task a_choice_made_under_another_policy_version_is_refused()
    {
        var token = await fixture.CreateUserAndGetAccessTokenAsync();

        await SaveAsync(token, new SaveConsentRequest(2, Analytics: true, Marketing: true), HttpStatusCode.BadRequest);

        Assert.Null((await PreferencesAsync(token)).Consent);
    }

    [Fact]
    public async Task preferences_need_a_login()
    {
        await fixture.Host.Scenario(s =>
        {
            s.Put.Json(new SaveConsentRequest(1, true, true)).ToUrl("/api/account/consent");
            s.StatusCodeShouldBe(HttpStatusCode.Unauthorized);
        });
        await fixture.Host.Scenario(s =>
        {
            s.Get.Url("/api/account/preferences");
            s.StatusCodeShouldBe(HttpStatusCode.Unauthorized);
        });
    }

    [Fact]
    public async Task each_person_has_their_own_preferences()
    {
        var ada = await fixture.CreateUserAndGetAccessTokenAsync();
        var bob = await fixture.CreateUserAndGetAccessTokenAsync();

        await SaveAsync(ada, new SaveConsentRequest(1, Analytics: true, Marketing: true), HttpStatusCode.OK);

        Assert.NotNull((await PreferencesAsync(ada)).Consent);
        Assert.Null((await PreferencesAsync(bob)).Consent);
    }

    [Fact]
    public async Task the_data_export_includes_the_saved_choices()
    {
        var token = await fixture.CreateUserAndGetAccessTokenAsync();
        await SaveAsync(token, new SaveConsentRequest(1, Analytics: true, Marketing: false), HttpStatusCode.OK);

        var export = await fixture.Host.Scenario(s =>
        {
            s.Get.Url("/api/account/export");
            s.WithBearerToken(token);
            s.StatusCodeShouldBeOk();
        });

        Assert.Contains("\"preferences\":{\"consent\":{\"version\":1,\"analytics\":true,\"marketing\":false", export.ReadAsText().Replace(" ", "", StringComparison.Ordinal).Replace("\n", "", StringComparison.Ordinal), StringComparison.Ordinal);
    }

    [Fact]
    public async Task deleting_the_account_deletes_the_preferences()
    {
        var token = await fixture.CreateUserAndGetAccessTokenAsync();
        var userId = (await fixture.Host.Scenario(s =>
        {
            s.Get.Url("/api/auth/me");
            s.WithBearerToken(token);
        })).ReadAsJson<MeResponse>()!.UserId;
        await SaveAsync(token, new SaveConsentRequest(1, Analytics: true, Marketing: true), HttpStatusCode.OK);

        // Waits for the AccountDeleted message to be handled.
        await fixture.Host.ExecuteAndWaitAsync(() => fixture.Host.Scenario(s =>
        {
            s.Post.Json(new DeleteAccountRequest("P@ssword123!")).ToUrl("/api/account/delete");
            s.WithBearerToken(token);
            s.StatusCodeShouldBe(HttpStatusCode.NoContent);
        }));

        using var scope = fixture.Host.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IUserPreferencesStore>();
        Assert.Null((await store.GetAsync(userId, CancellationToken.None)).Consent);
    }

    private async Task<CookieConsent?> SaveAsync(string token, SaveConsentRequest request, HttpStatusCode status)
    {
        var result = await fixture.Host.Scenario(s =>
        {
            s.Put.Json(request).ToUrl("/api/account/consent");
            s.WithBearerToken(token);
            s.StatusCodeShouldBe(status);
        });
        return status == HttpStatusCode.OK ? result.ReadAsJson<CookieConsent>() : null;
    }

    private async Task<UserPreferences> PreferencesAsync(string token)
        => (await fixture.Host.Scenario(s =>
        {
            s.Get.Url("/api/account/preferences");
            s.WithBearerToken(token);
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<UserPreferences>()!;
#endif
}
