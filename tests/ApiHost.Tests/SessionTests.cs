using System.Net;
using Alba;
using ApiHost.Features.Account;
using ApiHost.Features.Auth;
using ApiHost.Identity;

namespace ApiHost.Tests;

// Identity only (excluded otherwise by template.json): Settings → Sessions, where the user is
// signed in, and signing sessions out.
[Collection("api")]
public class SessionTests
{
    private const string Password = "P@ssword123!";
    private const string Laptop = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) Chrome/140.0.0.0 Safari/537.36";
    private const string Phone = "Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) Version/18.0 Mobile Safari/604.1";

    private readonly AppFixture _fixture;

    public SessionTests(AppFixture fixture)
    {
        _fixture = fixture;
    }

    private async Task<string> NewUserAsync()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        await _fixture.RegisterConfirmedUserAsync(email, Password);
        return email;
    }

    private async Task<LoginResponse> LoginAsync(string email, string userAgent)
        => (await _fixture.Host.Scenario(s =>
        {
            s.Post.Json(new LoginRequest(email, Password)).ToUrl("/api/auth/login");
            s.WithRequestHeader("User-Agent", userAgent);
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<LoginResponse>()!;

    private async Task<RefreshResponse?> RefreshAsync(string refreshToken, HttpStatusCode expected)
    {
        var result = await _fixture.Host.Scenario(s =>
        {
            s.Post.Json(new RefreshRequest(refreshToken)).ToUrl("/api/auth/refresh");
            s.StatusCodeShouldBe(expected);
        });
        return expected == HttpStatusCode.OK ? result.ReadAsJson<RefreshResponse>() : null;
    }

    private async Task<List<SessionSummary>> SessionsAsync(string accessToken)
        => (await _fixture.Host.Scenario(s =>
        {
            s.Get.Url("/api/account/sessions");
            s.WithBearerToken(accessToken);
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<List<SessionSummary>>()!;

    [Fact]
    public async Task each_sign_in_is_a_session_that_keeps_its_id_when_refreshed()
    {
        var email = await NewUserAsync();
        var laptop = await LoginAsync(email, Laptop);
        var phone = await LoginAsync(email, Phone);

        var sessions = await SessionsAsync(laptop.AccessToken);
        Assert.Equal(2, sessions.Count);
        Assert.True(sessions[0].Current);
        Assert.Equal(Laptop, sessions[0].UserAgent);
        Assert.Equal(Phone, sessions[1].UserAgent);

        // Refreshing rotates the token, but it's the same session.
        var refreshed = (await RefreshAsync(phone.RefreshToken!, HttpStatusCode.OK))!;
        var afterwards = await SessionsAsync(refreshed.AccessToken);
        Assert.Equal(sessions.Select(s => s.Id).Order(), afterwards.Select(s => s.Id).Order());
        Assert.Equal(sessions[1].Id, Assert.Single(afterwards, s => s.Current).Id);
        Assert.Equal(sessions[1].StartedAt, afterwards.Single(s => s.Current).StartedAt);
    }

    private Task<IScenarioResult> EndAsync(string accessToken, string url, string? password, HttpStatusCode expected)
        => _fixture.Host.Scenario(s =>
        {
            s.Post.Json(new EndSessionsRequest(password)).ToUrl(url);
            s.WithBearerToken(accessToken);
            s.StatusCodeShouldBe(expected);
        });

    [Fact]
    public async Task ending_sessions_needs_the_password()
    {
        var email = await NewUserAsync();
        var laptop = await LoginAsync(email, Laptop);
        var phone = await LoginAsync(email, Phone);
        var phoneSession = (await SessionsAsync(phone.AccessToken)).Single(s => s.Current);

        await EndAsync(laptop.AccessToken, $"/api/account/sessions/{phoneSession.Id}/sign-out", null, HttpStatusCode.BadRequest);
        await EndAsync(laptop.AccessToken, "/api/account/sessions/sign-out-others", "not-the-password", HttpStatusCode.BadRequest);

        await RefreshAsync(phone.RefreshToken!, HttpStatusCode.OK);
    }

    [Fact]
    public async Task signing_out_a_session_ends_it_and_not_the_others()
    {
        var email = await NewUserAsync();
        var laptop = await LoginAsync(email, Laptop);
        var phone = await LoginAsync(email, Phone);
        var tablet = await LoginAsync(email, Phone);
        var phoneSession = (await SessionsAsync(phone.AccessToken)).Single(s => s.Current);

        await EndAsync(laptop.AccessToken, $"/api/account/sessions/{phoneSession.Id}/sign-out", Password, HttpStatusCode.NoContent);

        await RefreshAsync(phone.RefreshToken!, HttpStatusCode.Unauthorized);
        await RefreshAsync(tablet.RefreshToken!, HttpStatusCode.OK);
        Assert.Equal(2, (await SessionsAsync(laptop.AccessToken)).Count);

        // Another user's session, or one already ended, isn't found.
        await EndAsync(laptop.AccessToken, $"/api/account/sessions/{phoneSession.Id}/sign-out", Password, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task signing_out_everywhere_else_keeps_this_session()
    {
        var email = await NewUserAsync();
        var laptop = await LoginAsync(email, Laptop);
        var phone = await LoginAsync(email, Phone);

        await EndAsync(laptop.AccessToken, "/api/account/sessions/sign-out-others", Password, HttpStatusCode.NoContent);

        await RefreshAsync(phone.RefreshToken!, HttpStatusCode.Unauthorized);
        var refreshed = (await RefreshAsync(laptop.RefreshToken!, HttpStatusCode.OK))!;
        Assert.True(Assert.Single(await SessionsAsync(refreshed.AccessToken)).Current);
    }
}
