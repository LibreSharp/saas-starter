#if (Identity)
using System.Net;
using ApiHost.Features.Account;
using ApiHost.Features.Auth;
using ApiHost.Features.Notifications;
using ApiHost.Identity;
using ApiHost.Identity.Email;
using ApiHost.Notifications;
using Microsoft.IdentityModel.JsonWebTokens;
using Wolverine.Tracking;
#endif
using System.Globalization;
using Alba;
using ApiHost.Localization;

namespace ApiHost.Tests;

// The server's texts in the reader's language (Localization/Texts.cs): English is the text itself,
// another language is a catalog of translations, and the language of a request is the client's
// Accept-Language header, when it's one of Localization:Languages (Thai, in these tests).
[Collection("api")]
public class LocalizationTests
{
    public LocalizationTests(AppFixture fixture)
    {
        _fixture = fixture;
        Texts.Register("th", new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Language must be one of: {0}."] = "ภาษาต้องเป็นหนึ่งใน: {0}",
            ["Hello {0}"] = "สวัสดี {0}",
            ["{0} joined {1}"] = "{0} เข้าร่วม {1}",
            ["Your password was changed"] = "รหัสผ่านของคุณถูกเปลี่ยน",
            ["Todo reminders you set"] = "การเตือนงานที่คุณตั้ง",
        });
    }

    private readonly AppFixture _fixture;

    [Fact]
    public void a_text_is_its_own_english_and_a_translation_where_there_is_one()
    {
        using (UserLanguage.Use("en"))
        {
            Assert.Equal("Hello Wayne", Texts.T("Hello {0}", "Wayne"));
            Assert.Equal("Not translated", Texts.T("Not translated"));
        }

        using (UserLanguage.Use("th"))
        {
            Assert.Equal("สวัสดี Wayne", Texts.T("Hello {0}", "Wayne"));
            Assert.Equal("Not translated", Texts.T("Not translated"));
        }
    }

    [Fact]
    public void a_language_is_in_force_only_inside_use()
    {
        var before = CultureInfo.CurrentUICulture;
        using (UserLanguage.Use("th"))
        {
            Assert.Equal("th", CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
        }

        Assert.Equal(before, CultureInfo.CurrentUICulture);
        // No choice, or one the server doesn't know, is the default language (English here), not
        // whatever the thread was in.
        using (UserLanguage.Use("not a language"))
        {
            Assert.Equal("en", CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
        }
    }

#if (Identity)
    [Fact]
    public async Task the_language_and_time_zone_are_saved_with_the_preferences()
    {
        var token = await _fixture.CreateUserAndGetAccessTokenAsync();

        await _fixture.Host.Scenario(s =>
        {
            s.Put.Json(new SaveLanguageRequest("TH")).ToUrl("/api/account/language");
            s.WithBearerToken(token);
            s.StatusCodeShouldBeOk();
        });
        await _fixture.Host.Scenario(s =>
        {
            s.Put.Json(new SaveTimeZoneRequest("Asia/Bangkok")).ToUrl("/api/account/time-zone");
            s.WithBearerToken(token);
            s.StatusCodeShouldBeOk();
        });

        var preferences = (await _fixture.Host.Scenario(s =>
        {
            s.Get.Url("/api/account/preferences");
            s.WithBearerToken(token);
        })).ReadAsJson<UserPreferences>()!;
        Assert.Equal("th", preferences.Language);
        Assert.Equal("Asia/Bangkok", preferences.TimeZone);
        Assert.Equal(TimeSpan.FromHours(7), preferences.TimeZoneFor().BaseUtcOffset);

        await _fixture.Host.Scenario(s =>
        {
            s.Put.Json(new SaveLanguageRequest(null)).ToUrl("/api/account/language");
            s.WithBearerToken(token);
            s.StatusCodeShouldBeOk();
        });
    }

    [Fact]
    public async Task an_unknown_language_or_time_zone_is_refused_in_the_requests_language()
    {
        var token = await _fixture.CreateUserAndGetAccessTokenAsync();

        var thai = await _fixture.Host.Scenario(s =>
        {
            s.Put.Json(new SaveLanguageRequest("fr")).ToUrl("/api/account/language");
            s.WithBearerToken(token);
            s.WithRequestHeader("Accept-Language", "th");
            s.StatusCodeShouldBe(HttpStatusCode.BadRequest);
        });
        Assert.Equal("ภาษาต้องเป็นหนึ่งใน: en, th", FirstError(await thai.ReadAsTextAsync()));

        var english = await _fixture.Host.Scenario(s =>
        {
            s.Put.Json(new SaveLanguageRequest("fr")).ToUrl("/api/account/language");
            s.WithBearerToken(token);
            s.WithRequestHeader("Accept-Language", "de, fr;q=0.9");
            s.StatusCodeShouldBe(HttpStatusCode.BadRequest);
        });
        Assert.Equal("Language must be one of: en, th.", FirstError(await english.ReadAsTextAsync()));

        await _fixture.Host.Scenario(s =>
        {
            s.Put.Json(new SaveTimeZoneRequest("Mars/Olympus")).ToUrl("/api/account/time-zone");
            s.WithBearerToken(token);
            s.StatusCodeShouldBe(HttpStatusCode.BadRequest);
        });
    }

    // The first message of the first field of a validation problem (JSON escapes Thai, so parse it).
    private static string? FirstError(string problem)
        => System.Text.Json.JsonDocument.Parse(problem).RootElement.GetProperty("errors").EnumerateObject().First().Value[0].GetString();

    private sealed record User(string Id, string Email, string AccessToken);

    private async Task<User> SignUpAsync(string? language = null)
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        await _fixture.RegisterConfirmedUserAsync(email, "P@ssword123!");
        var tokens = (await _fixture.Host.Scenario(s =>
        {
            s.Post.Json(new LoginRequest(email, "P@ssword123!")).ToUrl("/api/auth/login");
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<LoginResponse>()!;
        if (language is not null)
        {
            await _fixture.Host.Scenario(s =>
            {
                s.Put.Json(new SaveLanguageRequest(language)).ToUrl("/api/account/language");
                s.WithBearerToken(tokens.AccessToken);
                s.StatusCodeShouldBeOk();
            });
        }

        return new User(new JsonWebToken(tokens.AccessToken).Subject, email, tokens.AccessToken);
    }

    [Fact]
    public async Task a_notification_and_its_email_are_in_the_recipients_language_not_the_senders()
    {
        var thai = await SignUpAsync("th");
        var english = await SignUpAsync();

        // Both are published from a request in Thai, as an admin's might be.
        using (UserLanguage.Use("th"))
        {
            foreach (var user in new[] { thai, english })
            {
                await _fixture.Host.ExecuteAndWaitAsync(context => context.PublishAsync(new SendNotification(
                    user.Id, NotificationCategories.Reminders, "{0} joined {1}", Link: "/todos", Arguments: ["Wayne", "Acme"])).AsTask());
            }
        }

        async Task<string> TitleAsync(User user) => (await _fixture.Host.Scenario(s =>
        {
            s.Get.Url("/api/notifications");
            s.WithBearerToken(user.AccessToken);
        })).ReadAsJson<NotificationList>()!.Notifications.Single().Title;

        Assert.Equal("Wayne เข้าร่วม Acme", await TitleAsync(thai));
        Assert.Equal("Wayne joined Acme", await TitleAsync(english));
        Assert.Contains(_fixture.Emails.SentTo(thai.Email), m => m.Subject == "Wayne เข้าร่วม Acme");
        Assert.Contains(_fixture.Emails.SentTo(english.Email), m => m.Subject == "Wayne joined Acme");
    }

    [Fact]
    public async Task a_security_email_is_in_the_recipients_language()
    {
        var thai = await SignUpAsync("th");

        await _fixture.Host.ExecuteAndWaitAsync(context => context.PublishAsync(
            new SendSecurityNotice(thai.Id, SecurityChange.PasswordChanged, "http://localhost")).AsTask());

        Assert.Contains(_fixture.Emails.SentTo(thai.Email), m => m.Subject == "รหัสผ่านของคุณถูกเปลี่ยน");
    }

    [Fact]
    public void no_saved_time_zone_is_utc()
        => Assert.Equal(TimeZoneInfo.Utc, new UserPreferences().TimeZoneFor());
#endif
}
