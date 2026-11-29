#if (Identity)
using System.Net;
using ApiHost.Features.Account;
using ApiHost.Features.Auth;
using ApiHost.Identity;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
#endif
using Alba;
using ApiHost.Features.Legal;
using ApiHost.Legal;

namespace ApiHost.Tests;

// The terms and privacy policy (Legal/LegalOptions.cs). The test app has none, as a new app doesn't.
[Collection("api")]
public class LegalTests(AppFixture fixture)
{
    [Fact]
    public async Task there_are_no_terms_until_they_are_set()
    {
        var options = (await fixture.Host.Scenario(s => s.Get.Url("/api/legal/options"))).ReadAsJson<LegalOptionsResponse>()!;

        Assert.Null(options.TermsUrl);
        Assert.Null(options.PrivacyUrl);
        Assert.Equal(1, options.Version);
    }

    [Theory]
    [InlineData("/terms", true)]
    [InlineData("https://example.com/privacy", true)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("//evil.example.com/terms", false)]
    [InlineData("terms", false)]
    public void the_links_are_checked_at_startup(string url, bool valid)
    {
        Assert.Equal(valid, !LegalOptions.Problems(new LegalOptions { TermsUrl = url }).Any());
        Assert.Equal(valid, !LegalOptions.Problems(new LegalOptions { PrivacyUrl = url }).Any());
    }
#if (Identity)

    [Fact]
    public async Task with_terms_signing_up_needs_them_accepted_and_records_it()
    {
        var turnedOn = Options.Create(new LegalOptions { TermsUrl = "/terms", Version = 3 });
        var email = $"{Guid.NewGuid():N}@example.com";

        var refused = await RegisterAsync(new RegisterRequest(email, "P@ssword123!"), turnedOn);
        Assert.IsType<ValidationProblem>(refused);
        var olderVersion = await RegisterAsync(new RegisterRequest(email, "P@ssword123!", AcceptedTermsVersion: 2), turnedOn);
        Assert.IsType<ValidationProblem>(olderVersion);

        var created = await RegisterAsync(new RegisterRequest(email, "P@ssword123!", AcceptedTermsVersion: 3), turnedOn);
        Assert.IsType<Created>(created);

        using var scope = fixture.Host.Services.CreateScope();
        var user = await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByEmailAsync(email);
        var terms = (await scope.ServiceProvider.GetRequiredService<IUserPreferencesStore>().GetAsync(user!.Id, CancellationToken.None)).Terms;
        Assert.Equal(3, terms?.Version);
    }

    [Fact]
    public async Task without_terms_signing_up_records_nothing()
    {
        var token = await fixture.CreateUserAndGetAccessTokenAsync();

        Assert.Null((await PreferencesAsync(token)).Terms);
    }

    [Fact]
    public async Task accepting_the_current_terms_after_signing_in_is_recorded()
    {
        var token = await fixture.CreateUserAndGetAccessTokenAsync();

        await fixture.Host.Scenario(s =>
        {
            s.Put.Json(new AcceptTermsRequest(2)).ToUrl("/api/account/terms");
            s.WithBearerToken(token);
            s.StatusCodeShouldBe(HttpStatusCode.BadRequest);
        });
        await fixture.Host.Scenario(s =>
        {
            s.Put.Json(new AcceptTermsRequest(1)).ToUrl("/api/account/terms");
            s.WithBearerToken(token);
            s.StatusCodeShouldBeOk();
        });

        var terms = (await PreferencesAsync(token)).Terms!;
        Assert.Equal(1, terms.Version);
        Assert.True(terms.AcceptedAt > DateTimeOffset.UtcNow.AddMinutes(-1));
    }

    [Fact]
    public async Task the_theme_is_saved_with_the_preferences()
    {
        var token = await fixture.CreateUserAndGetAccessTokenAsync();
        Assert.Null((await PreferencesAsync(token)).Theme);

        await fixture.Host.Scenario(s =>
        {
            s.Put.Json(new SaveThemeRequest("purple")).ToUrl("/api/account/theme");
            s.WithBearerToken(token);
            s.StatusCodeShouldBe(HttpStatusCode.BadRequest);
        });
        await fixture.Host.Scenario(s =>
        {
            s.Put.Json(new SaveThemeRequest("dark")).ToUrl("/api/account/theme");
            s.WithBearerToken(token);
            s.StatusCodeShouldBeOk();
        });

        Assert.Equal("dark", (await PreferencesAsync(token)).Theme);
    }

    [Fact]
    public async Task saving_one_preference_keeps_the_others()
    {
        var token = await fixture.CreateUserAndGetAccessTokenAsync();
        await fixture.Host.Scenario(s =>
        {
            s.Put.Json(new SaveConsentRequest(1, Analytics: true, Marketing: false)).ToUrl("/api/account/consent");
            s.WithBearerToken(token);
        });
        await fixture.Host.Scenario(s =>
        {
            s.Put.Json(new SaveThemeRequest("light")).ToUrl("/api/account/theme");
            s.WithBearerToken(token);
        });

        var preferences = await PreferencesAsync(token);
        Assert.Equal("light", preferences.Theme);
        Assert.True(preferences.Consent?.Analytics);
    }

    // Calls the endpoint itself, with the terms turned on (the test app has none).
    private async Task<object> RegisterAsync(RegisterRequest request, IOptions<LegalOptions> legal)
    {
        using var scope = fixture.Host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var (result, _) = await RegisterEndpoint.Post(
            request,
            services.GetRequiredService<UserManager<ApplicationUser>>(),
            services.GetRequiredService<IOptionsSnapshot<AccountOptions>>(),
            legal,
            services.GetRequiredService<IUserPreferencesStore>(),
            services.GetRequiredService<KnownDevices>(),
            TimeProvider.System,
            services.GetRequiredService<IConfiguration>(),
            new DefaultHttpContext { RequestServices = services },
            CancellationToken.None);
        return result.Result;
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
