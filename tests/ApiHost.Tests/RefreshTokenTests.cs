using System.Net;
using Alba;
using ApiHost.Features.Account;
using ApiHost.Features.Auth;
using ApiHost.Identity;
using ApiHost.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
#if (IsMarten)
using Marten;
#elif (IsEfCore)
using ApiHost.Data.EfCore;
using Microsoft.EntityFrameworkCore;
#endif
#if (Saas)
using ApiHost.Features.Organisations;
using ApiHost.Organisations;
using Microsoft.IdentityModel.JsonWebTokens;
#endif

namespace ApiHost.Tests;

// Where clients keep refresh tokens (RefreshTokenCookie): browsers in an HttpOnly cookie, other
// apps in the response body. And rotation's grace period, which lets several tabs (or an app
// retrying) refresh with the same token at once.
[Collection("api")]
public class RefreshTokenTests(AppFixture fixture)
{
    private const string Password = "P@ssword123!";
    private const string CookieHeader = RefreshTokenCookie.RequestHeader;

    private async Task<string> NewUserAsync()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        await fixture.RegisterConfirmedUserAsync(email, Password);
        return email;
    }

    // Logs in as a mobile app would: the refresh token comes back in the body.
    private async Task<LoginResponse> LoginAsAppAsync(string email)
        => (await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new LoginRequest(email, Password)).ToUrl("/api/auth/login");
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<LoginResponse>()!;

    // Logs in as the browser client does, returning the cookie the API set.
    private async Task<(LoginResponse Tokens, string Cookie)> LoginAsBrowserAsync(string email)
    {
        var result = await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new LoginRequest(email, Password)).ToUrl("/api/auth/login");
            s.WithRequestHeader(CookieHeader, "true");
            s.StatusCodeShouldBeOk();
        });
        return (result.ReadAsJson<LoginResponse>()!, RefreshCookieOf(result)!);
    }

    private Task<IScenarioResult> RefreshAsBrowserAsync(string cookie, HttpStatusCode expected, bool sendHeader = true)
        => fixture.Host.Scenario(s =>
        {
            s.Post.Json(new RefreshRequest()).ToUrl("/api/auth/refresh");
            s.WithRequestHeader("Cookie", $"{RefreshTokenCookie.Name}={cookie}");
            if (sendHeader)
            {
                s.WithRequestHeader(CookieHeader, "true");
            }

            s.StatusCodeShouldBe(expected);
        });

    private Task<IScenarioResult> RefreshAsAppAsync(string? refreshToken, HttpStatusCode expected)
        => fixture.Host.Scenario(s =>
        {
            s.Post.Json(new RefreshRequest(refreshToken)).ToUrl("/api/auth/refresh");
            s.StatusCodeShouldBe(expected);
        });

    private static string? SetCookieHeader(IScenarioResult result)
        => result.Context.Response.Headers.SetCookie
            .FirstOrDefault(c => c is not null && c.StartsWith($"{RefreshTokenCookie.Name}=", StringComparison.Ordinal));

    // The refresh token in the response's Set-Cookie, or null if it set none (or deleted it).
    private static string? RefreshCookieOf(IScenarioResult result)
    {
        var value = SetCookieHeader(result)?.Split(';')[0][(RefreshTokenCookie.Name.Length + 1)..];
        return string.IsNullOrEmpty(value) ? null : Uri.UnescapeDataString(value);
    }

    [Fact]
    public async Task a_browser_gets_its_refresh_token_in_an_http_only_cookie_and_never_in_the_body()
    {
        var (tokens, cookie) = await LoginAsBrowserAsync(await NewUserAsync());

        Assert.Null(tokens.RefreshToken);
        Assert.False(string.IsNullOrEmpty(tokens.AccessToken));
        Assert.False(string.IsNullOrEmpty(cookie));

        var setCookie = SetCookieHeader(await RefreshAsBrowserAsync(cookie, HttpStatusCode.OK))!.ToLowerInvariant();
        Assert.Contains("httponly", setCookie, StringComparison.Ordinal);
        Assert.Contains("samesite=strict", setCookie, StringComparison.Ordinal);
        Assert.Contains("path=/api", setCookie, StringComparison.Ordinal);
        Assert.Contains("expires=", setCookie, StringComparison.Ordinal);
    }

    [Fact]
    public async Task over_https_the_cookie_is_secure_and_prefixed_and_the_old_name_still_works()
    {
        var email = await NewUserAsync();
        var secureName = SecureCookies.Prefix + RefreshTokenCookie.Name;
        var login = await fixture.Host.Scenario(s =>
        {
            s.ConfigureHttpContext(context => context.Request.IsHttps = true);
            s.Post.Json(new LoginRequest(email, Password)).ToUrl("/api/auth/login");
            s.WithRequestHeader(CookieHeader, "true");
            s.StatusCodeShouldBeOk();
        });
        var setCookie = login.Context.Response.Headers.SetCookie
            .Single(c => c is not null && c.StartsWith($"{secureName}=", StringComparison.Ordinal))!;
        Assert.Contains("secure", setCookie.ToLowerInvariant(), StringComparison.Ordinal);
        var token = Uri.UnescapeDataString(setCookie.Split(';')[0][(secureName.Length + 1)..]);

        // Apps before v0.10.0 set it without the prefix: still accepted, and replaced.
        var refreshed = await fixture.Host.Scenario(s =>
        {
            s.ConfigureHttpContext(context => context.Request.IsHttps = true);
            s.Post.Json(new RefreshRequest()).ToUrl("/api/auth/refresh");
            s.WithRequestHeader("Cookie", $"{RefreshTokenCookie.Name}={token}");
            s.WithRequestHeader(CookieHeader, "true");
            s.StatusCodeShouldBeOk();
        });
        var cookies = refreshed.Context.Response.Headers.SetCookie.ToList();
        Assert.Contains(cookies, c => c!.StartsWith($"{secureName}=", StringComparison.Ordinal));
        Assert.Contains(cookies, c => c!.StartsWith($"{RefreshTokenCookie.Name}=;", StringComparison.Ordinal));
    }

    [Fact]
    public void a_session_ends_after_its_lifetime_however_often_it_is_refreshed()
    {
        var tokens = fixture.Host.Services.GetRequiredService<JwtTokenService>();
        var options = fixture.Host.Services.GetRequiredService<IOptions<JwtOptions>>().Value;

        var fresh = tokens.RefreshTokenExpiry(DateTimeOffset.UtcNow);
        Assert.True(fresh - DateTimeOffset.UtcNow > TimeSpan.FromDays(options.RefreshTokenLifetimeDays - 1));

        var started = DateTimeOffset.UtcNow.AddDays(-(options.SessionLifetimeDays - 1));
        Assert.Equal(started.AddDays(options.SessionLifetimeDays), tokens.RefreshTokenExpiry(started));
    }

    [Fact]
    public async Task a_browser_refreshes_with_its_cookie_which_rotates()
    {
        var (_, cookie) = await LoginAsBrowserAsync(await NewUserAsync());

        var refreshed = await RefreshAsBrowserAsync(cookie, HttpStatusCode.OK);
        var body = refreshed.ReadAsJson<RefreshResponse>()!;
        Assert.Null(body.RefreshToken);
        Assert.False(string.IsNullOrEmpty(body.AccessToken));

        var rotated = RefreshCookieOf(refreshed);
        Assert.NotNull(rotated);
        Assert.NotEqual(cookie, rotated, StringComparer.Ordinal);
        await RefreshAsBrowserAsync(rotated, HttpStatusCode.OK);
    }

    [Fact]
    public async Task the_cookie_is_ignored_without_the_header_so_other_sites_cannot_use_it()
    {
        var (_, cookie) = await LoginAsBrowserAsync(await NewUserAsync());

        // What a cross-site form or image would send: the cookie (if the browser sent it at all,
        // which SameSite=Strict stops) but no custom header.
        await RefreshAsBrowserAsync(cookie, HttpStatusCode.Unauthorized, sendHeader: false);
        await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new LogoutRequest()).ToUrl("/api/auth/logout");
            s.WithRequestHeader("Cookie", $"{RefreshTokenCookie.Name}={cookie}");
            s.StatusCodeShouldBe(HttpStatusCode.NoContent);
        });

        // Neither signed the browser out.
        await RefreshAsBrowserAsync(cookie, HttpStatusCode.OK);
    }

    [Fact]
    public async Task logging_out_in_a_browser_revokes_the_session_and_deletes_the_cookie()
    {
        var (_, cookie) = await LoginAsBrowserAsync(await NewUserAsync());

        var logout = await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new LogoutRequest()).ToUrl("/api/auth/logout");
            s.WithRequestHeader("Cookie", $"{RefreshTokenCookie.Name}={cookie}");
            s.WithRequestHeader(CookieHeader, "true");
            s.StatusCodeShouldBe(HttpStatusCode.NoContent);
        });

        Assert.NotNull(SetCookieHeader(logout));
        Assert.Null(RefreshCookieOf(logout));
        await RefreshAsBrowserAsync(cookie, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task a_refused_cookie_is_deleted()
    {
        var refused = await RefreshAsBrowserAsync("not-a-real-token", HttpStatusCode.Unauthorized);

        Assert.NotNull(SetCookieHeader(refused));
        Assert.Null(RefreshCookieOf(refused));
    }

    [Fact]
    public async Task an_app_keeps_getting_its_refresh_token_in_the_body_and_no_cookie()
    {
        var email = await NewUserAsync();
        var login = await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new LoginRequest(email, Password)).ToUrl("/api/auth/login");
            s.StatusCodeShouldBeOk();
        });
        Assert.Null(SetCookieHeader(login));
        var tokens = login.ReadAsJson<LoginResponse>()!;
        Assert.False(string.IsNullOrEmpty(tokens.RefreshToken));

        var refreshed = await RefreshAsAppAsync(tokens.RefreshToken, HttpStatusCode.OK);
        Assert.Null(SetCookieHeader(refreshed));
        Assert.False(string.IsNullOrEmpty(refreshed.ReadAsJson<RefreshResponse>()!.RefreshToken));
    }

    [Fact]
    public async Task a_browser_can_swap_a_token_from_the_body_for_a_cookie()
    {
        // As after "Continue with Google": the token arrives in the URL, and the client swaps it.
        var tokens = await LoginAsAppAsync(await NewUserAsync());

        var swapped = await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new RefreshRequest(tokens.RefreshToken)).ToUrl("/api/auth/refresh");
            s.WithRequestHeader(CookieHeader, "true");
            s.StatusCodeShouldBeOk();
        });

        Assert.Null(swapped.ReadAsJson<RefreshResponse>()!.RefreshToken);
        await RefreshAsBrowserAsync(RefreshCookieOf(swapped)!, HttpStatusCode.OK);
    }

    [Fact]
    public async Task two_tabs_refreshing_with_the_same_cookie_at_once_both_stay_signed_in()
    {
        var (_, cookie) = await LoginAsBrowserAsync(await NewUserAsync());

        // Both tabs send the cookie before either has seen the other's new one.
        var first = await RefreshAsBrowserAsync(cookie, HttpStatusCode.OK);
        var second = await RefreshAsBrowserAsync(cookie, HttpStatusCode.OK);

        // Neither was taken for theft: both new tokens work.
        await RefreshAsBrowserAsync(RefreshCookieOf(first)!, HttpStatusCode.OK);
        await RefreshAsBrowserAsync(RefreshCookieOf(second)!, HttpStatusCode.OK);
    }

    [Fact]
    public async Task an_app_retrying_a_refresh_whose_response_it_lost_stays_signed_in()
    {
        var tokens = await LoginAsAppAsync(await NewUserAsync());

        var lost = (await RefreshAsAppAsync(tokens.RefreshToken, HttpStatusCode.OK)).ReadAsJson<RefreshResponse>()!;
        var retried = (await RefreshAsAppAsync(tokens.RefreshToken, HttpStatusCode.OK)).ReadAsJson<RefreshResponse>()!;

        Assert.NotEqual(lost.RefreshToken, retried.RefreshToken, StringComparer.Ordinal);
        await RefreshAsAppAsync(retried.RefreshToken, HttpStatusCode.OK);
    }

    [Fact]
    public async Task reusing_a_rotated_token_after_the_grace_period_signs_out_every_session()
    {
        var email = await NewUserAsync();
        var stolen = await LoginAsAppAsync(email);
        var otherDevice = await LoginAsAppAsync(email);

        var rotated = (await RefreshAsAppAsync(stolen.RefreshToken, HttpStatusCode.OK)).ReadAsJson<RefreshResponse>()!;
        await RevokedLongAgoAsync(stolen.RefreshToken!);

        await RefreshAsAppAsync(stolen.RefreshToken, HttpStatusCode.Unauthorized);

        // Taken as theft: every session of the user ends, the rotated one and other devices too.
        await RefreshAsAppAsync(rotated.RefreshToken, HttpStatusCode.Unauthorized);
        await RefreshAsAppAsync(otherDevice.RefreshToken, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task a_logged_out_token_is_refused_even_within_the_grace_period()
    {
        var tokens = await LoginAsAppAsync(await NewUserAsync());

        await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new LogoutRequest(tokens.RefreshToken)).ToUrl("/api/auth/logout");
            s.StatusCodeShouldBe(HttpStatusCode.NoContent);
        });

        // The grace period is only for rotated tokens, not revoked ones.
        await RefreshAsAppAsync(tokens.RefreshToken, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task a_just_replaced_token_cannot_restart_a_session_that_was_logged_out()
    {
        var first = await LoginAsAppAsync(await NewUserAsync());
        var second = (await RefreshAsAppAsync(first.RefreshToken, HttpStatusCode.OK)).ReadAsJson<RefreshResponse>()!;

        await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new LogoutRequest(second.RefreshToken)).ToUrl("/api/auth/logout");
            s.StatusCodeShouldBe(HttpStatusCode.NoContent);
        });

        await RefreshAsAppAsync(first.RefreshToken, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task a_just_replaced_token_cannot_restart_a_session_after_a_password_change()
    {
        var email = await NewUserAsync();
        var owner = await LoginAsAppAsync(email);
        var stolen = await LoginAsAppAsync(email);
        await RefreshAsAppAsync(stolen.RefreshToken, HttpStatusCode.OK);

        await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new ChangePasswordRequest(Password, "An0ther-P@ssword!")).ToUrl("/api/account/password");
            s.WithBearerToken(owner.AccessToken);
            s.StatusCodeShouldBeOk();
        });

        await RefreshAsAppAsync(stolen.RefreshToken, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task a_refresh_with_no_token_and_no_cookie_is_refused()
    {
        await RefreshAsAppAsync(null, HttpStatusCode.Unauthorized);
    }

    // Moves a rotated token's revoke time back past the grace period.
    private async Task RevokedLongAgoAsync(string refreshToken)
    {
        var hash = JwtTokenService.HashToken(refreshToken);
        var longAgo = DateTimeOffset.UtcNow.AddMinutes(-10);
        using var scope = fixture.Host.Services.CreateScope();
#if (IsMarten)
        var session = scope.ServiceProvider.GetRequiredService<IDocumentSession>();
        var token = await session.Query<RefreshToken>().SingleAsync(t => t.TokenHash == hash);
        token.RevokedAtUtc = longAgo;
        session.Store(token);
        await session.SaveChangesAsync();
#elif (IsEfCore)
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.RefreshTokens.Where(t => t.TokenHash == hash).ExecuteUpdateAsync(t => t.SetProperty(x => x.RevokedAtUtc, longAgo));
#endif
    }
#if (Saas)

    [Fact]
    public async Task tabs_sharing_the_cookie_each_keep_their_own_organisation()
    {
        var email = await NewUserAsync();
        var (tokens, cookie) = await LoginAsBrowserAsync(email);
        var personal = OrganisationOf(tokens.AccessToken);
        var team = (await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new CreateOrganisationRequest("Team")).ToUrl("/api/organisations");
            s.WithBearerToken(tokens.AccessToken);
            s.StatusCodeShouldBe(HttpStatusCode.Created);
        })).ReadAsJson<OrganisationCreationResponse>()!.Id;

        // Tab 2 switches to the team; the shared cookie now holds the team's session.
        var switched = await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new SwitchOrganisationRequest(team)).ToUrl("/api/organisations/switch");
            s.WithBearerToken(tokens.AccessToken);
            s.WithRequestHeader("Cookie", $"{RefreshTokenCookie.Name}={cookie}");
            s.WithRequestHeader(CookieHeader, "true");
            s.StatusCodeShouldBeOk();
        });
        Assert.Equal(team, OrganisationOf(switched.ReadAsJson<LoginResponse>()!.AccessToken));
        cookie = RefreshCookieOf(switched)!;

        // Tab 1 refreshes with that cookie and asks to stay in the personal organisation.
        var tab1 = await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new RefreshRequest(OrganisationId: personal)).ToUrl("/api/auth/refresh");
            s.WithRequestHeader("Cookie", $"{RefreshTokenCookie.Name}={cookie}");
            s.WithRequestHeader(CookieHeader, "true");
            s.StatusCodeShouldBeOk();
        });
        Assert.Equal(personal, OrganisationOf(tab1.ReadAsJson<RefreshResponse>()!.AccessToken));
    }

    [Fact]
    public async Task a_refresh_cannot_choose_an_organisation_the_user_is_not_in()
    {
        var tokens = await LoginAsAppAsync(await NewUserAsync());
        var own = OrganisationOf(tokens.AccessToken);

        var refreshed = (await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new RefreshRequest(tokens.RefreshToken, Guid.NewGuid())).ToUrl("/api/auth/refresh");
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<RefreshResponse>()!;

        // Someone else's (or no) organisation: the session stays in one of the user's own.
        Assert.Equal(own, OrganisationOf(refreshed.AccessToken));
    }

    private static Guid OrganisationOf(string accessToken)
        => Guid.Parse(new JsonWebToken(accessToken).GetClaim(OrganisationClaims.OrganisationId).Value);
#endif
}
