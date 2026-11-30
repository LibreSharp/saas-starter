using System.Net;
using Alba;
using ApiHost.Features.Account;
using ApiHost.Features.Auth;
using ApiHost.Identity;
using ApiHost.Pictures;
using ApiHost.Storage;
using ApiHost.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Wolverine;
using Wolverine.Tracking;
#if (Saas)
using ApiHost.Features.Organisations;
using ApiHost.Organisations;
using Microsoft.IdentityModel.JsonWebTokens;
#endif

namespace ApiHost.Tests;

// With accounts only (excluded otherwise by template.json): profile pictures, organisation logos,
// and the checks on what may be uploaded.
[Collection("api")]
public class PictureTests(AppFixture fixture)
{
    // Tiny real pictures, made with Pillow.
    private static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAMAAAACCAYAAACddGYaAAAAE0lEQVR4nGM8EaDxnwEKmBiQAAA02AJDvTYreAAAAABJRU5ErkJggg==");
    private static readonly byte[] Jpeg = Convert.FromBase64String("/9j/4AAQSkZJRgABAQAAAQABAAD/2wBDAAgGBgcGBQgHBwcJCQgKDBQNDAsLDBkSEw8UHRofHh0aHBwgJC4nICIsIxwcKDcpLDAxNDQ0Hyc5PTgyPC4zNDL/2wBDAQkJCQwLDBgNDRgyIRwhMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjL/wAARCAAEAAUDASIAAhEBAxEB/8QAHwAAAQUBAQEBAQEAAAAAAAAAAAECAwQFBgcICQoL/8QAtRAAAgEDAwIEAwUFBAQAAAF9AQIDAAQRBRIhMUEGE1FhByJxFDKBkaEII0KxwRVS0fAkM2JyggkKFhcYGRolJicoKSo0NTY3ODk6Q0RFRkdISUpTVFVWV1hZWmNkZWZnaGlqc3R1dnd4eXqDhIWGh4iJipKTlJWWl5iZmqKjpKWmp6ipqrKztLW2t7i5usLDxMXGx8jJytLT1NXW19jZ2uHi4+Tl5ufo6erx8vP09fb3+Pn6/8QAHwEAAwEBAQEBAQEBAQAAAAAAAAECAwQFBgcICQoL/8QAtREAAgECBAQDBAcFBAQAAQJ3AAECAxEEBSExBhJBUQdhcRMiMoEIFEKRobHBCSMzUvAVYnLRChYkNOEl8RcYGRomJygpKjU2Nzg5OkNERUZHSElKU1RVVldYWVpjZGVmZ2hpanN0dXZ3eHl6goOEhYaHiImKkpOUlZaXmJmaoqOkpaanqKmqsrO0tba3uLm6wsPExcbHyMnK0tPU1dbX2Nna4uPk5ebn6Onq8vP09fb3+Pn6/9oADAMBAAIRAxEAPwDOooor5s+4P//Z");
    private static readonly byte[] WebPLossy = Convert.FromBase64String("UklGRjoAAABXRUJQVlA4IC4AAADQAQCdASoHAAYAAUAmJaACdLoB+AADsAD+6Di/+YJX5Bu1D/7B384D84D+igAA");
    private static readonly byte[] WebPLossless = Convert.FromBase64String("UklGRh4AAABXRUJQVlA4TBEAAAAvCMABAAdQqCIXpf+BiOh/AAA=");
    private static readonly byte[] WebPExtended = Convert.FromBase64String("UklGRkgAAABXRUJQVlA4WAoAAAAQAAAACgAACQAAQUxQSAoAAAABB1DAiAhERP8DVlA4IBgAAAAwAQCdASoLAAoAAUAmJaQAA3AA/v0gUAA=");
    private static readonly byte[] WidePng = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAB9AAAAAKCAYAAADsOsW+AAAAhklEQVR4nO3ZQRHAIADAsDI1yEE2rjYZ445EQf8de803AAAAAAAAALjc83cAAAAAAAAAAJzAQAcAAAAAAACADHQAAAAAAAAAqAx0AAAAAAAAAKgMdAAAAAAAAACoDHQAAAAAAAAAqAx0AAAAAAAAAKgMdAAAAAAAAACoDHQAAAAAAAAAqOoDj+0CU7bf924AAAAASUVORK5CYII=");

    private const string Password = "P@ssword123!";

    public static TheoryData<string, string, int, int> Pictures => new()
    {
        { nameof(Png), "image/png", 3, 2 },
        { nameof(Jpeg), "image/jpeg", 5, 4 },
        { nameof(WebPLossy), "image/webp", 7, 6 },
        { nameof(WebPLossless), "image/webp", 9, 8 },
        { nameof(WebPExtended), "image/webp", 11, 10 },
    };

    private static byte[] Sample(string name) => name switch
    {
        nameof(Png) => Png,
        nameof(Jpeg) => Jpeg,
        nameof(WebPLossy) => WebPLossy,
        nameof(WebPLossless) => WebPLossless,
        _ => WebPExtended,
    };

    [Theory]
    [MemberData(nameof(Pictures))]
    public void recognises_pictures_and_their_size_from_the_bytes(string sample, string contentType, int width, int height)
    {
        var image = ImageFiles.Read(Sample(sample));

        Assert.NotNull(image);
        Assert.Equal((contentType, width, height), (image.ContentType, image.Width, image.Height));
    }

    [Fact]
    public void anything_else_is_not_a_picture()
    {
        Assert.Null(ImageFiles.Read("<svg xmlns='http://www.w3.org/2000/svg'><script>alert(1)</script></svg>"u8));
        Assert.Null(ImageFiles.Read("<html><body>hello</body></html>"u8));
        Assert.Null(ImageFiles.Read(Png.AsSpan(0, 20)));
        Assert.Null(ImageFiles.Read(Jpeg.AsSpan(0, 30)));
        Assert.Null(ImageFiles.Read([]));
    }

    [Theory]
    [MemberData(nameof(Pictures))]
    public async Task a_user_uploads_a_picture_that_anyone_with_the_url_can_see(string sample, string contentType, int width, int height)
    {
        _ = (width, height);
        var token = await fixture.CreateUserAndGetAccessTokenAsync();

        var me = await UploadAsync("/api/account/picture", token, Sample(sample), HttpStatusCode.OK);
        Assert.NotNull(me!.PictureUrl);
        Assert.Equal(me.PictureUrl, (await MeAsync(token)).PictureUrl);

        // Without a login, as an <img> would ask for it.
        using var browser = fixture.Host.Server.CreateClient();
        using var picture = await browser.GetAsync(me.PictureUrl, TestContext.Current.CancellationToken);
        Assert.Equal(Sample(sample), await picture.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        Assert.Equal(contentType, picture.Content.Headers.ContentType?.MediaType);
        Assert.Equal("public, max-age=31536000, immutable", picture.Headers.CacheControl?.ToString());
        Assert.Equal("default-src 'none'; sandbox", picture.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Fact]
    public async Task a_new_picture_replaces_the_old_one_which_is_deleted()
    {
        var token = await fixture.CreateUserAndGetAccessTokenAsync();
        var first = (await UploadAsync("/api/account/picture", token, Png, HttpStatusCode.OK))!.PictureUrl!;

        MeResponse? second = null;
        await fixture.Host.ExecuteAndWaitAsync(async () => second = await UploadAsync("/api/account/picture", token, Jpeg, HttpStatusCode.OK));

        Assert.NotEqual(first, second!.PictureUrl, StringComparer.Ordinal);
        await fixture.Host.Scenario(s =>
        {
            s.Get.Url(first);
            s.StatusCodeShouldBe(HttpStatusCode.NotFound);
        });
    }

    [Fact]
    public async Task removing_the_picture_deletes_it()
    {
        var token = await fixture.CreateUserAndGetAccessTokenAsync();
        var url = (await UploadAsync("/api/account/picture", token, Png, HttpStatusCode.OK))!.PictureUrl!;

        await fixture.Host.ExecuteAndWaitAsync(() => fixture.Host.Scenario(s =>
        {
            s.Delete.Url("/api/account/picture");
            s.WithBearerToken(token);
            s.StatusCodeShouldBeOk();
        }));

        Assert.Null((await MeAsync(token)).PictureUrl);
        await fixture.Host.Scenario(s =>
        {
            s.Get.Url(url);
            s.StatusCodeShouldBe(HttpStatusCode.NotFound);
        });
    }

    [Fact]
    public async Task only_small_real_pictures_are_accepted()
    {
        var token = await fixture.CreateUserAndGetAccessTokenAsync();

        await UploadAsync("/api/account/picture", token, "<svg xmlns='http://www.w3.org/2000/svg'/>"u8.ToArray(), HttpStatusCode.BadRequest);
        await UploadAsync("/api/account/picture", token, WidePng, HttpStatusCode.BadRequest);
        await UploadAsync("/api/account/picture", token, [.. Png, .. new byte[PictureFiles.MaxBytes]], HttpStatusCode.BadRequest);

        Assert.Null((await MeAsync(token)).PictureUrl);
    }

    [Fact]
    public async Task uploading_needs_a_login()
        => await UploadAsync("/api/account/picture", token: null, Png, HttpStatusCode.Unauthorized);

    [Theory]
    [InlineData("/media/tests/file.png")]
    [InlineData("/media/users/abc/picture.png")]
    [InlineData("/media/users/abc/other-0123456789abcdef0123456789abcdef.png")]
    [InlineData("/media/users/abc/picture-0123456789abcdef0123456789abcdef.png")]
    public async Task only_existing_pictures_are_served(string url)
        => await fixture.Host.Scenario(s =>
        {
            s.Get.Url(url);
            s.StatusCodeShouldBe(HttpStatusCode.NotFound);
        });

    [Fact]
    public async Task a_deleted_accounts_files_are_deleted()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        await fixture.RegisterConfirmedUserAsync(email, Password);
        var token = (await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new LoginRequest(email, Password)).ToUrl("/api/auth/login");
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<LoginResponse>()!.AccessToken;
        var me = (await UploadAsync("/api/account/picture", token, Png, HttpStatusCode.OK))!;

        await fixture.Host.ExecuteAndWaitAsync(() => fixture.Host.Scenario(s =>
        {
            s.Post.Json(new DeleteAccountRequest(Password)).ToUrl("/api/account/delete");
            s.WithBearerToken(token);
            s.StatusCodeShouldBe(HttpStatusCode.NoContent);
        }));

        Assert.Null(await fixture.Storage.GetInfoAsync(KeyOf(me.PictureUrl!), CancellationToken.None));
    }

    [Fact]
    public async Task uploads_are_limited_per_user_per_minute()
    {
        var token = await fixture.CreateUserAndGetAccessTokenAsync();
        for (var i = 0; i < new PictureOptions().UploadsPerMinute; i++)
        {
            await UploadAsync("/api/account/picture", token, Png, HttpStatusCode.OK);
        }

        await UploadAsync("/api/account/picture", token, Png, HttpStatusCode.TooManyRequests);

        // Someone else isn't affected.
        await UploadAsync("/api/account/picture", await fixture.CreateUserAndGetAccessTokenAsync(), Png, HttpStatusCode.OK);
    }

    [Fact]
    public async Task a_new_picture_is_checked_again_later_in_case_a_concurrent_change_won()
    {
        var token = await fixture.CreateUserAndGetAccessTokenAsync();
        MeResponse? me = null;

        var tracked = await fixture.Host.ExecuteAndWaitAsync(async () => me = await UploadAsync("/api/account/picture", token, Png, HttpStatusCode.OK));

        // Scheduled messages on durable local queues are recorded as sent, with a scheduled time.
        var recheck = Assert.Single(tracked.AllRecordsInOrder(), r => r.MessageEventType == MessageEventType.Sent && r.Message is DeletePictureIfUnused && r.Envelope?.ScheduledTime is not null);
        Assert.Equal(KeyOf(me!.PictureUrl!), ((DeletePictureIfUnused)recheck.Message!).Key);
        Assert.True(recheck.Envelope!.ScheduledTime > DateTimeOffset.UtcNow + PictureFiles.RecheckAfter - TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task the_check_deletes_a_picture_its_owner_no_longer_uses_and_keeps_the_one_they_do()
    {
        var token = await fixture.CreateUserAndGetAccessTokenAsync();
        var me = (await UploadAsync("/api/account/picture", token, Png, HttpStatusCode.OK))!;
        var current = KeyOf(me.PictureUrl!);

        // Left behind by an upload that lost a race with another.
        var stray = PictureFiles.NewKey(PictureFiles.UserFolder(me.UserId), "picture", ImageFiles.Read(Png)!);
        await fixture.Storage.SaveAsync(stray, new MemoryStream(Png), "image/png", CancellationToken.None);

        await fixture.Host.InvokeMessageAndWaitAsync(new DeletePictureIfUnused(stray));
        await fixture.Host.InvokeMessageAndWaitAsync(new DeletePictureIfUnused(current));

        Assert.Null(await fixture.Storage.GetInfoAsync(stray, CancellationToken.None));
        Assert.NotNull(await fixture.Storage.GetInfoAsync(current, CancellationToken.None));
    }

    [Fact]
    public async Task the_check_never_deletes_files_it_doesnt_recognise()
    {
        var key = $"tests/{Guid.NewGuid():N}/report.png";
        await fixture.Storage.SaveAsync(key, new MemoryStream(Png), "image/png", CancellationToken.None);

        await fixture.Host.InvokeMessageAndWaitAsync(new DeletePictureIfUnused(key));
        await fixture.Host.InvokeMessageAndWaitAsync(new DeletePictureIfUnused($"elsewhere/{Guid.NewGuid():N}/picture.png"));

        Assert.NotNull(await fixture.Storage.GetInfoAsync(key, CancellationToken.None));
    }

    [Fact]
    public async Task a_picture_whose_owner_couldnt_be_saved_is_deleted_again()
    {
        var image = ImageFiles.Read(Png)!;
        var refused = $"tests/{Guid.NewGuid():N}/picture.png";
        var failed = $"tests/{Guid.NewGuid():N}/picture.png";

        var outcome = await PictureFiles.SaveAndUseAsync(fixture.Storage, refused, Png, image,
            () => Task.FromResult(("refused", new Wolverine.OutgoingMessages(), false)), CancellationToken.None);
        await Assert.ThrowsAsync<InvalidOperationException>(() => PictureFiles.SaveAndUseAsync<string>(fixture.Storage, failed, Png, image,
            () => throw new InvalidOperationException("the database is down"), CancellationToken.None));

        Assert.False(outcome.Saved);
        Assert.Null(await fixture.Storage.GetInfoAsync(refused, CancellationToken.None));
        Assert.Null(await fixture.Storage.GetInfoAsync(failed, CancellationToken.None));
    }

    [Fact]
    public async Task an_account_is_deleted_even_while_file_storage_is_unreachable_and_its_files_follow()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        await fixture.RegisterConfirmedUserAsync(email, Password);
        var token = (await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new LoginRequest(email, Password)).ToUrl("/api/auth/login");
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<LoginResponse>()!.AccessToken;
        var me = (await UploadAsync("/api/account/picture", token, Png, HttpStatusCode.OK))!;
        var folder = $"{PictureFiles.UserFolder(me.UserId)}/";

        ITrackedSession tracked;
        var failuresBefore = fixture.Storage.Failures;
        using (fixture.Storage.FailUnder(folder))
        {
            // Don't wait here for the failed deletion's retries.
            tracked = await fixture.Host.TrackActivity()
                .IgnoreMessageType<DeleteStoredFiles>()
                .ExecuteAndWaitAsync((Func<IMessageContext, Task>)(_ => fixture.Host.Scenario(s =>
                {
                    s.Post.Json(new DeleteAccountRequest(Password)).ToUrl("/api/account/delete");
                    s.WithBearerToken(token);
                    s.StatusCodeShouldBe(HttpStatusCode.NoContent);
                })));

            // Every feature's clean-up of the account committed; only the files' deletion failed, on
            // its own.
            Assert.Contains(tracked.AllRecordsInOrder(), r => r.MessageEventType == MessageEventType.MessageSucceeded && r.Message is AccountDeleted);
            await WaitUntilAsync(() => fixture.Storage.Failures > failuresBefore);
            Assert.NotNull(await fixture.Storage.GetInfoAsync(KeyOf(me.PictureUrl!), CancellationToken.None));
        }

        // Once storage answers again, a retry deletes them (RetryDelays is shortened for the tests).
        var picture = KeyOf(me.PictureUrl!);
        await WaitUntilAsync(async () => await fixture.Storage.GetInfoAsync(picture, CancellationToken.None) is null);
    }

    [Fact]
    public async Task gravatar_is_off_unless_turned_on()
    {
        var options = (await fixture.Host.Scenario(s => s.Get.Url("/api/auth/options"))).ReadAsJson<AuthOptionsResponse>()!;
        var response = await fixture.Host.Scenario(s => s.Get.Url("/health/live"));

        Assert.False(options.Gravatar);
        Assert.DoesNotContain(PictureFiles.GravatarOrigin, response.Context.Response.Headers.ContentSecurityPolicy.ToString());
    }

    [Fact]
    public void turning_gravatar_on_lets_the_page_show_its_pictures()
    {
        var services = new ServiceCollection()
            .AddSingleton(fixture.Host.Services.GetRequiredService<IFileStorage>())
            .AddSingleton(Options.Create(new PictureOptions { Gravatar = true }))
            .AddSingleton(Options.Create(new ApiHost.Analytics.AnalyticsOptions()))
            .BuildServiceProvider();

        Assert.Contains(PictureFiles.GravatarOrigin, ContentSources.For(services).Images, StringComparer.Ordinal);
    }

    [Fact]
    public async Task pictures_are_served_outside_the_api_without_the_refresh_cookie()
    {
        var token = await fixture.CreateUserAndGetAccessTokenAsync();
        var url = (await UploadAsync("/api/account/picture", token, Png, HttpStatusCode.OK))!.PictureUrl!;

        Assert.StartsWith("/media/users/", url);
        Assert.False(url.StartsWith(RefreshTokenCookie.Path + "/", StringComparison.Ordinal));
    }
#if (Saas)

    [Fact]
    public async Task owners_and_admins_set_the_organisation_logo_and_members_see_it()
    {
        var owner = await SignUpAsync();
        var member = await SignUpAsync();
        await AddMemberAsync(owner.OrganisationId, member.UserId, OrganisationRoles.Member);
        var memberToken = await SwitchAsync(member, owner.OrganisationId);

        await UploadAsync("/api/organisation/logo", memberToken, Png, HttpStatusCode.Forbidden);

        var organisation = await UploadAsync<CurrentOrganisation>("/api/organisation/logo", owner.AccessToken, WebPLossless, HttpStatusCode.OK);
        Assert.NotNull(organisation!.LogoUrl);

        var seen = (await fixture.Host.Scenario(s =>
        {
            s.Get.Url("/api/organisation");
            s.WithBearerToken(memberToken);
        })).ReadAsJson<CurrentOrganisation>()!;
        Assert.Equal(organisation.LogoUrl, seen.LogoUrl);

        var mine = (await fixture.Host.Scenario(s =>
        {
            s.Get.Url("/api/organisations");
            s.WithBearerToken(memberToken);
        })).ReadAsJson<List<UserOrganisation>>()!;
        Assert.Equal(organisation.LogoUrl, mine.Single(o => o.Id == owner.OrganisationId).LogoUrl);

        await fixture.Host.Scenario(s =>
        {
            s.Delete.Url("/api/organisation/logo");
            s.WithBearerToken(memberToken);
            s.StatusCodeShouldBe(HttpStatusCode.Forbidden);
        });
    }

    [Fact]
    public async Task members_pictures_are_in_the_member_list()
    {
        var owner = await SignUpAsync();
        var me = (await UploadAsync("/api/account/picture", owner.AccessToken, Png, HttpStatusCode.OK))!;

        var members = (await fixture.Host.Scenario(s =>
        {
            s.Get.Url("/api/organisation/members");
            s.WithBearerToken(owner.AccessToken);
        })).ReadAsJson<List<OrganisationMember>>()!;

        Assert.Equal(me.PictureUrl, members.Single().PictureUrl);
    }

    [Fact]
    public async Task a_deleted_organisations_logo_is_deleted()
    {
        var owner = await SignUpAsync();
        var logo = (await UploadAsync<CurrentOrganisation>("/api/organisation/logo", owner.AccessToken, Png, HttpStatusCode.OK))!.LogoUrl!;

        await fixture.Host.ExecuteAndWaitAsync(() => fixture.Host.Scenario(s =>
        {
            s.Delete.Url("/api/organisation");
            s.WithBearerToken(owner.AccessToken);
            s.StatusCodeShouldBe(HttpStatusCode.NoContent);
        }));

        await fixture.Host.Scenario(s =>
        {
            s.Get.Url(logo);
            s.StatusCodeShouldBe(HttpStatusCode.NotFound);
        });
    }

    private sealed record Session(string UserId, LoginResponse Tokens)
    {
        public string AccessToken => Tokens.AccessToken;

        public Guid OrganisationId => Guid.Parse(new JsonWebToken(AccessToken).GetClaim(OrganisationClaims.OrganisationId).Value);
    }

    private async Task<Session> SignUpAsync()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        await fixture.RegisterConfirmedUserAsync(email, Password);
        var tokens = (await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new LoginRequest(email, Password)).ToUrl("/api/auth/login");
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<LoginResponse>()!;
        return new Session(new JsonWebToken(tokens.AccessToken).Subject, tokens);
    }

    private async Task AddMemberAsync(Guid organisationId, string userId, string role)
    {
        using var scope = fixture.Host.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IOrganisationStore>().AddMembershipAsync(new Membership
        {
            Id = Guid.CreateVersion7(),
            OrganisationId = organisationId,
            UserId = userId,
            Role = role,
            JoinedAt = DateTimeOffset.UtcNow,
        }, CancellationToken.None);
    }

    private async Task<string> SwitchAsync(Session session, Guid organisationId)
        => (await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new SwitchOrganisationRequest(organisationId, session.Tokens.RefreshToken)).ToUrl("/api/organisations/switch");
            s.WithBearerToken(session.AccessToken);
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<LoginResponse>()!.AccessToken;
#endif

    private static Task WaitUntilAsync(Func<bool> condition) => WaitUntilAsync(() => Task.FromResult(condition()));

    // Polls for up to 10 seconds.
    private static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        for (var i = 0; i < 200 && !await condition(); i++)
        {
            await Task.Delay(50);
        }

        Assert.True(await condition());
    }

    private static string KeyOf(string pictureUrl) => pictureUrl[(PictureFiles.Path.Length + 1)..];

    private async Task<MeResponse> MeAsync(string token)
        => (await fixture.Host.Scenario(s =>
        {
            s.Get.Url("/api/auth/me");
            s.WithBearerToken(token);
        })).ReadAsJson<MeResponse>()!;

    private Task<MeResponse?> UploadAsync(string url, string? token, byte[] body, HttpStatusCode expected)
        => UploadAsync<MeResponse>(url, token, body, expected);

    // PUTs the picture's bytes as the request body, as the browser does.
    private async Task<T?> UploadAsync<T>(string url, string? token, byte[] body, HttpStatusCode expected)
        where T : class
    {
        var result = await fixture.Host.Scenario(s =>
        {
            s.Put.Url(url);
            s.ConfigureHttpContext(context =>
            {
                context.Request.Body = new MemoryStream(body);
                context.Request.ContentLength = body.Length;
                context.Request.ContentType = "application/octet-stream";
            });
            if (token is not null)
            {
                s.WithBearerToken(token);
            }

            s.StatusCodeShouldBe(expected);
        });
        return expected == HttpStatusCode.OK ? result.ReadAsJson<T>() : null;
    }
}
