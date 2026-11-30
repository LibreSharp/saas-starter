using System.Net;
using Alba;
using ApiHost.Features.Account;
using ApiHost.Features.Auth;
using ApiHost.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Wolverine.Tracking;

namespace ApiHost.Tests;

// Identity only (excluded otherwise by template.json): emails about sign-ins from new devices,
// lockouts and recovery codes, confirming it's you before changing the email, breached passwords,
// and the product news choice.
[Collection("api")]
public class AccountProtectionTests
{
    private const string Password = "P@ssword123!";
    private const string NewSignIn = "A new sign-in to your account";
    private const string Laptop = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) Chrome/140.0.0.0 Safari/537.36";
    private const string Phone = "Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) Version/18.0 Mobile/15E148 Safari/604.1";

    private readonly AppFixture _fixture;

    public AccountProtectionTests(AppFixture fixture)
    {
        _fixture = fixture;
    }

    private static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

    // Signs in, waiting for any email it sends. Returns the tokens and the known-device cookie.
    private async Task<(LoginResponse Tokens, string? Cookie)> LoginAsync(string email, string userAgent, string? cookie = null)
    {
        IScenarioResult result = null!;
        await _fixture.Host.ExecuteAndWaitAsync(async () => result = await _fixture.Host.Scenario(s =>
        {
            s.Post.Json(new LoginRequest(email, Password)).ToUrl("/api/auth/login");
            s.WithRequestHeader("User-Agent", userAgent);
            if (cookie is not null)
            {
                s.WithRequestHeader("Cookie", cookie);
            }

            s.StatusCodeShouldBeOk();
        }));
        return (result.ReadAsJson<LoginResponse>()!, KnownDeviceCookie(result));
    }

    private static string? KnownDeviceCookie(IScenarioResult result)
        => result.Context.Response.Headers.SetCookie
            .Select(header => header!.Split(';')[0])
            .FirstOrDefault(pair => pair.StartsWith(KnownDevices.CookieName + "=", StringComparison.Ordinal));

    private int NewSignInEmails(string email)
        => _fixture.Emails.SentTo(email).Count(m => m.Subject == NewSignIn);

    [Fact]
    public async Task a_sign_in_from_a_new_device_is_emailed_and_a_known_one_is_not()
    {
        var email = NewEmail();
        await _fixture.RegisterConfirmedUserAsync(email, Password);

        // The first sign-in here: nothing has signed in from this laptop before.
        var (_, laptopCookie) = await LoginAsync(email, Laptop);
        var notice = Assert.Single(_fixture.Emails.SentTo(email), m => m.Subject == NewSignIn);
        Assert.Contains("Chrome on Windows", notice.TextBody, StringComparison.Ordinal);
        Assert.Contains("/settings", notice.TextBody, StringComparison.Ordinal);
        Assert.NotNull(laptopCookie);

        // The same browser again, with its cookie: known.
        await LoginAsync(email, Laptop, laptopCookie);
        Assert.Equal(1, NewSignInEmails(email));

        // A phone: new.
        await LoginAsync(email, Phone);
        Assert.Equal(2, NewSignInEmails(email));

        // The same browser on another computer (no cookie) is new too, though it sends the same User-Agent.
        await LoginAsync(email, Laptop);
        Assert.Equal(3, NewSignInEmails(email));
        Assert.Contains(_fixture.Emails.SentTo(email), m => m.Subject == NewSignIn && m.TextBody.Contains("Safari on iPhone", StringComparison.Ordinal));
    }

    [Fact]
    public async Task the_browser_that_registered_is_already_known()
    {
        var email = NewEmail();
        // Waits for the confirmation email too, which is sent in the background.
        IScenarioResult? registered = null;
        await _fixture.Host.ExecuteAndWaitAsync(async () => registered = await _fixture.Host.Scenario(s =>
        {
            s.Post.Json(new RegisterRequest(email, Password)).ToUrl("/api/auth/register");
            s.StatusCodeShouldBe(HttpStatusCode.Created);
        }), timeoutInMilliseconds: 30_000);
        var cookie = KnownDeviceCookie(registered!);
        Assert.NotNull(cookie);

        var query = _fixture.Emails.LinkQuery(email, "/confirm-email");
        await _fixture.Host.Scenario(s =>
        {
            s.Post.Json(new ConfirmEmailRequest(query["userId"]!, query["token"]!)).ToUrl("/api/auth/confirm-email");
            s.StatusCodeShouldBe(HttpStatusCode.NoContent);
        });

        await LoginAsync(email, Laptop, cookie);
        Assert.Equal(0, NewSignInEmails(email));
    }

    [Fact]
    public async Task a_made_up_cookie_does_not_make_a_device_known()
    {
        var email = NewEmail();
        await _fixture.RegisterConfirmedUserAsync(email, Password);

        await LoginAsync(email, Laptop, $"{KnownDevices.CookieName}=made-up");
        Assert.Equal(1, NewSignInEmails(email));
    }

    [Fact]
    public async Task a_lockout_is_emailed_once()
    {
        var email = NewEmail();
        await _fixture.RegisterConfirmedUserAsync(email, Password);

        // Five wrong passwords lock the account; a sixth while locked sends nothing more.
        for (var i = 0; i < 6; i++)
        {
            await _fixture.Host.ExecuteAndWaitAsync(() => _fixture.Host.Scenario(s =>
            {
                s.Post.Json(new LoginRequest(email, "wrong-password")).ToUrl("/api/auth/login");
                s.StatusCodeShouldBe(i < 4 ? HttpStatusCode.Unauthorized : HttpStatusCode.Forbidden);
            }));
        }

        var notice = Assert.Single(_fixture.Emails.SentTo(email), m => m.Subject == "Your account was locked");
        Assert.Contains("/forgot-password", notice.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task signing_in_with_a_recovery_code_is_emailed_with_how_many_are_left()
    {
        var email = NewEmail();
        await _fixture.RegisterConfirmedUserAsync(email, Password);
        string code;
        using (var scope = _fixture.Host.Services.CreateScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = (await userManager.FindByEmailAsync(email))!;
            await userManager.ResetAuthenticatorKeyAsync(user);
            await userManager.SetTwoFactorEnabledAsync(user, true);
            code = (await userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, TwoFactor.RecoveryCodeCount))!.First();
        }

        var refused = await _fixture.Host.Scenario(s =>
        {
            s.Post.Json(new LoginRequest(email, Password)).ToUrl("/api/auth/login");
            s.StatusCodeShouldBe(HttpStatusCode.Forbidden);
        });
        var ticket = refused.ReadAsJson<ProblemDetails>()!.Extensions[LoginProblems.TwoFactorTicketKey]!.ToString()!;
        await _fixture.Host.ExecuteAndWaitAsync(() => _fixture.Host.Scenario(s =>
        {
            s.Post.Json(new TwoFactorLoginRequest(ticket, code)).ToUrl("/api/auth/two-factor");
            s.StatusCodeShouldBeOk();
        }));

        var notice = Assert.Single(_fixture.Emails.SentTo(email), m => m.Subject == "A recovery code was used");
        Assert.Contains($"Recovery codes left: {TwoFactor.RecoveryCodeCount - 1}.", notice.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task changing_the_email_needs_the_password()
    {
        var email = NewEmail();
        await _fixture.RegisterConfirmedUserAsync(email, Password);
        var (tokens, _) = await LoginAsync(email, Laptop);

        async Task<ValidationProblemDetails?> ChangeAsync(string? password, HttpStatusCode expected)
        {
            var result = await _fixture.Host.Scenario(s =>
            {
                s.Put.Json(new UpdateProfileRequest(NewEmail(), null, password)).ToUrl("/api/account/profile");
                s.WithBearerToken(tokens.AccessToken);
                s.StatusCodeShouldBe(expected);
            });
            return expected == HttpStatusCode.BadRequest ? result.ReadAsJson<ValidationProblemDetails>() : null;
        }

        Assert.True((await ChangeAsync(null, HttpStatusCode.BadRequest))!.Errors.ContainsKey("CurrentPassword"));
        Assert.True((await ChangeAsync("wrong-password", HttpStatusCode.BadRequest))!.Errors.ContainsKey("CurrentPassword"));
        await ChangeAsync(Password, HttpStatusCode.OK);

        // The display name alone needs nothing more.
        await _fixture.Host.Scenario(s =>
        {
            s.Put.Json(new UpdateProfileRequest(email, "Ada")).ToUrl("/api/account/profile");
            s.WithBearerToken(tokens.AccessToken);
            s.StatusCodeShouldBeOk();
        });
    }

    [Fact]
    public async Task wrong_passwords_when_confirming_count_towards_a_lockout()
    {
        var email = NewEmail();
        await _fixture.RegisterConfirmedUserAsync(email, Password);
        var (tokens, _) = await LoginAsync(email, Laptop);

        for (var i = 0; i < 5; i++)
        {
            await _fixture.Host.Scenario(s =>
            {
                s.Post.Json(new DeleteAccountRequest("wrong-password")).ToUrl("/api/account/delete");
                s.WithBearerToken(tokens.AccessToken);
                s.StatusCodeShouldBe(HttpStatusCode.BadRequest);
            });
        }

        // Locked: even the right password doesn't work now.
        await _fixture.Host.Scenario(s =>
        {
            s.Post.Json(new DeleteAccountRequest(Password)).ToUrl("/api/account/delete");
            s.WithBearerToken(tokens.AccessToken);
            s.StatusCodeShouldBe(HttpStatusCode.BadRequest);
        });
    }

    [Fact]
    public async Task me_says_what_confirming_needs()
    {
        var email = NewEmail();
        await _fixture.RegisterConfirmedUserAsync(email, Password);
        var (tokens, _) = await LoginAsync(email, Laptop);

        var me = (await _fixture.Host.Scenario(s =>
        {
            s.Get.Url("/api/auth/me");
            s.WithBearerToken(tokens.AccessToken);
        })).ReadAsJson<MeResponse>()!;
        Assert.True(me.HasPassword);
        Assert.False(me.TwoFactorEnabled);
    }

    [Fact]
    public async Task a_breached_password_is_refused_without_sending_it()
    {
        var email = NewEmail();
        var result = await _fixture.Host.Scenario(s =>
        {
            s.Post.Json(new RegisterRequest(email, FakePwnedPasswords.Breached)).ToUrl("/api/auth/register");
            s.StatusCodeShouldBe(HttpStatusCode.BadRequest);
        });

        Assert.True(result.ReadAsJson<ValidationProblemDetails>()!.Errors.ContainsKey(BreachedPasswordValidator.ErrorCode));
        lock (_fixture.PwnedPasswords.Requests)
        {
            Assert.All(_fixture.PwnedPasswords.Requests, prefix => Assert.Equal(5, prefix.Length));
        }
    }

    [Fact]
    public async Task passwords_are_accepted_while_the_breach_service_is_down()
    {
        _fixture.PwnedPasswords.Down = true;
        try
        {
            await _fixture.Host.Scenario(s =>
            {
                s.Post.Json(new RegisterRequest(NewEmail(), FakePwnedPasswords.Breached)).ToUrl("/api/auth/register");
                s.StatusCodeShouldBe(HttpStatusCode.Created);
            });
        }
        finally
        {
            _fixture.PwnedPasswords.Down = false;
        }
    }

    [Fact]
    public void only_a_listed_hash_with_a_count_is_a_match()
    {
        const string range = "0018A45C4D1DEF81644B54AB7F969B88D65:0\r\n00D4F6E8FA6EECAD2A3AA415EEC418D38EC:2\r\n";
        Assert.True(BreachedPasswordValidator.IsListed(range, "00d4f6e8fa6eecad2a3aa415eec418d38ec"));
        Assert.False(BreachedPasswordValidator.IsListed(range, "0018A45C4D1DEF81644B54AB7F969B88D65")); // Padding.
        Assert.False(BreachedPasswordValidator.IsListed(range, "11111111111111111111111111111111111"));
    }

    [Fact]
    public async Task the_product_news_choice_is_kept_with_when_it_was_made()
    {
        var email = NewEmail();
        await _fixture.Host.ExecuteAndWaitAsync(() => _fixture.Host.Scenario(s =>
        {
            s.Post.Json(new RegisterRequest(email, Password, ProductNews: true)).ToUrl("/api/auth/register");
            s.StatusCodeShouldBe(HttpStatusCode.Created);
        }), timeoutInMilliseconds: 30_000);
        var query = _fixture.Emails.LinkQuery(email, "/confirm-email");
        await _fixture.Host.Scenario(s =>
        {
            s.Post.Json(new ConfirmEmailRequest(query["userId"]!, query["token"]!)).ToUrl("/api/auth/confirm-email");
            s.StatusCodeShouldBe(HttpStatusCode.NoContent);
        });
        var (tokens, _) = await LoginAsync(email, Laptop);

        async Task<UserPreferences> PreferencesAsync() => (await _fixture.Host.Scenario(s =>
        {
            s.Get.Url("/api/account/preferences");
            s.WithBearerToken(tokens.AccessToken);
        })).ReadAsJson<UserPreferences>()!;

        var atSignUp = (await PreferencesAsync()).ProductNews;
        Assert.True(atSignUp?.Subscribed);

        await _fixture.Host.Scenario(s =>
        {
            s.Put.Json(new SaveProductNewsRequest(Subscribed: false)).ToUrl("/api/account/product-news");
            s.WithBearerToken(tokens.AccessToken);
            s.StatusCodeShouldBeOk();
        });
        var changed = (await PreferencesAsync()).ProductNews;
        Assert.False(changed?.Subscribed);
        Assert.True(changed!.ChosenAt >= atSignUp!.ChosenAt);
    }

    [Fact]
    public async Task an_unticked_box_at_sign_up_is_kept_as_no()
    {
        var email = NewEmail();
        await _fixture.RegisterConfirmedUserAsync(email, Password);
        var (tokens, _) = await LoginAsync(email, Laptop);

        var preferences = (await _fixture.Host.Scenario(s =>
        {
            s.Get.Url("/api/account/preferences");
            s.WithBearerToken(tokens.AccessToken);
        })).ReadAsJson<UserPreferences>()!;
        Assert.False(preferences.ProductNews?.Subscribed);
        Assert.NotNull(preferences.ProductNews);
    }
}
