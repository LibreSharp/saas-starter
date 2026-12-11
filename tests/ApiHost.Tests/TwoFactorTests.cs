using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Alba;
using ApiHost.Features.Account;
using ApiHost.Features.Admin;
using ApiHost.Features.Auth;
using ApiHost.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Wolverine.Tracking;

namespace ApiHost.Tests;

// Identity only (excluded otherwise by template.json): two-factor authentication with an
// authenticator app (Identity/TwoFactor.cs). Codes are worked out here the way an app does.
[Collection("api")]
public class TwoFactorTests
{
    private const string Password = "P@ssword123!";

    private readonly AppFixture _fixture;

    public TwoFactorTests(AppFixture fixture)
    {
        _fixture = fixture;
    }

    private static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

    // A code works only once (ApplicationUserManager), so each call for a key gives a code for a
    // different 30-second step, as an app shows a new code every 30 seconds: counted from the step
    // of the key's first code, so two calls never land on the same step, and within the minute
    // either side that Identity accepts.
    private static readonly int[] StepsAfterFirst = [0, 1, -1, 2];
    private static readonly ConcurrentDictionary<string, (long FirstStep, int Given)> CodesGiven = new(StringComparer.Ordinal);

    private static string Code(string sharedKey)
    {
        // The key as the app shows it (groups of four) or not: the same key.
        var key = sharedKey.Replace(" ", string.Empty, StringComparison.Ordinal).ToUpperInvariant();
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30;
        var (firstStep, given) = CodesGiven.AddOrUpdate(key, (now, 0), (_, codes) => (codes.FirstStep, codes.Given + 1));
        return CodeAt(sharedKey, firstStep + StepsAfterFirst[given % StepsAfterFirst.Length]);
    }

    // RFC 6238, as authenticator apps work it out: HMAC-SHA1 of the 30-second step since 1970.
    private static string Code(string sharedKey, TimeSpan offset)
        => CodeAt(sharedKey, (DateTimeOffset.UtcNow + offset).ToUnixTimeSeconds() / 30);

    private static string CodeAt(string sharedKey, long step)
    {
        var key = Base32Decode(sharedKey.Replace(" ", string.Empty, StringComparison.Ordinal).ToUpperInvariant());
        var counter = new byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counter, step);
        var hash = HMACSHA1.HashData(key, counter);
        var at = hash[^1] & 0x0f;
        var number = ((hash[at] & 0x7f) << 24) | (hash[at + 1] << 16) | (hash[at + 2] << 8) | hash[at + 3];
        return (number % 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
    }

    // A code the app won't show for a while yet, so it's wrong now.
    private static string WrongCode(string sharedKey) => Code(sharedKey, TimeSpan.FromMinutes(10));

    private static byte[] Base32Decode(string text)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var bytes = new List<byte>();
        int buffer = 0, bits = 0;
        foreach (var c in text.TrimEnd('='))
        {
            buffer = (buffer << 5) | alphabet.IndexOf(c, StringComparison.Ordinal);
            bits += 5;
            if (bits >= 8)
            {
                bits -= 8;
                bytes.Add((byte)((buffer >> bits) & 0xff));
            }
        }

        return [.. bytes];
    }

    private Task<IScenarioResult> LoginAsync(string email, HttpStatusCode expected) =>
        _fixture.Host.Scenario(s =>
        {
            s.Post.Json(new LoginRequest(email, Password)).ToUrl("/api/auth/login");
            s.StatusCodeShouldBe(expected);
        });

    private Task<IScenarioResult> SecondStepAsync(string ticket, string code, HttpStatusCode expected) =>
        _fixture.Host.Scenario(s =>
        {
            s.Post.Json(new TwoFactorLoginRequest(ticket, code)).ToUrl("/api/auth/two-factor");
            s.StatusCodeShouldBe(expected);
        });

    private Task<IScenarioResult> PostAsync(string token, string url, object? body, HttpStatusCode expected) =>
        _fixture.Host.Scenario(s =>
        {
            if (body is null)
            {
                s.Post.Url(url);
            }
            else
            {
                s.Post.Json(body).ToUrl(url);
            }

            s.WithBearerToken(token);
            s.StatusCodeShouldBe(expected);
        });

    private static async Task<(string Reason, string? Ticket)> RefusalAsync(IScenarioResult result)
    {
        using var json = JsonDocument.Parse(await result.ReadAsTextAsync());
        var ticket = json.RootElement.TryGetProperty(LoginProblems.TwoFactorTicketKey, out var value) ? value.GetString() : null;
        return (json.RootElement.GetProperty(LoginProblems.ReasonKey).GetString()!, ticket);
    }

    // A confirmed user with two-factor on: their access token, key and recovery codes.
    private async Task<(string Email, string Token, string Key, IReadOnlyList<string> RecoveryCodes)> UserWithTwoFactorAsync()
    {
        var email = NewEmail();
        await _fixture.RegisterConfirmedUserAsync(email, Password);
        var token = (await LoginAsync(email, HttpStatusCode.OK)).ReadAsJson<LoginResponse>()!.AccessToken;

        var setup = (await PostAsync(token, "/api/account/two-factor/setup", null, HttpStatusCode.OK)).ReadAsJson<TwoFactorSetup>()!;
        var codes = (await PostAsync(token, "/api/account/two-factor/enable", new TwoFactorCodeRequest(Code(setup.SharedKey)), HttpStatusCode.OK))
            .ReadAsJson<RecoveryCodesResponse>()!.RecoveryCodes;
        return (email, token, setup.SharedKey, codes);
    }

    private async Task<string> TicketAsync(string email)
    {
        var (reason, ticket) = await RefusalAsync(await LoginAsync(email, HttpStatusCode.Forbidden));
        Assert.Equal("TwoFactorRequired", reason);
        return ticket!;
    }

    private async Task<TwoFactorStatus> StatusAsync(string token) =>
        (await _fixture.Host.Scenario(s =>
        {
            s.Get.Url("/api/account/two-factor");
            s.WithBearerToken(token);
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<TwoFactorStatus>()!;

    [Fact]
    public async Task setting_it_up_needs_a_code_from_the_app()
    {
        var email = NewEmail();
        await _fixture.RegisterConfirmedUserAsync(email, Password);
        var token = (await LoginAsync(email, HttpStatusCode.OK)).ReadAsJson<LoginResponse>()!.AccessToken;
        Assert.False((await StatusAsync(token)).Enabled);

        var setup = (await PostAsync(token, "/api/account/two-factor/setup", null, HttpStatusCode.OK)).ReadAsJson<TwoFactorSetup>()!;
        Assert.StartsWith("otpauth://totp/", setup.AuthenticatorUri, StringComparison.Ordinal);
        Assert.Contains(Uri.EscapeDataString(email), setup.AuthenticatorUri, StringComparison.Ordinal);

        await PostAsync(token, "/api/account/two-factor/enable", new TwoFactorCodeRequest(WrongCode(setup.SharedKey)), HttpStatusCode.BadRequest);
        Assert.False((await StatusAsync(token)).Enabled);

        var codes = (await PostAsync(token, "/api/account/two-factor/enable", new TwoFactorCodeRequest(Code(setup.SharedKey)), HttpStatusCode.OK))
            .ReadAsJson<RecoveryCodesResponse>()!.RecoveryCodes;
        Assert.Equal(TwoFactor.RecoveryCodeCount, codes.Count);
        Assert.Equal(new TwoFactorStatus(true, TwoFactor.RecoveryCodeCount, false), await StatusAsync(token));
    }

    [Fact]
    public async Task signing_in_with_the_password_then_needs_a_code()
    {
        var (email, _, key, _) = await UserWithTwoFactorAsync();

        var ticket = await TicketAsync(email);
        await SecondStepAsync(ticket, WrongCode(key), HttpStatusCode.Unauthorized);
        var tokens = (await SecondStepAsync(ticket, Code(key), HttpStatusCode.OK)).ReadAsJson<LoginResponse>()!;

        Assert.False(string.IsNullOrEmpty(tokens.AccessToken));
    }

    [Fact]
    public async Task a_code_from_the_app_works_once()
    {
        var (email, _, key, _) = await UserWithTwoFactorAsync();
        var code = Code(key);

        await SecondStepAsync(await TicketAsync(email), code, HttpStatusCode.OK);
        await SecondStepAsync(await TicketAsync(email), code, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task recovery_codes_are_long_and_stored_only_as_hashes()
    {
        var (email, _, _, codes) = await UserWithTwoFactorAsync();

        Assert.All(codes, code => Assert.Matches("^[A-Z2-9]{5}(-[A-Z2-9]{5}){4}$", code));
        using var scope = _fixture.Host.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = (await users.FindByEmailAsync(email))!;
        Assert.Equal(TwoFactor.RecoveryCodeCount, await users.CountRecoveryCodesAsync(user));
        Assert.False((await users.RedeemTwoFactorRecoveryCodeAsync(user, ApplicationUserManager.HashRecoveryCode(codes[0]))).Succeeded);
    }

    [Fact]
    public async Task a_recovery_code_works_once()
    {
        var (email, token, _, codes) = await UserWithTwoFactorAsync();

        // In lower case, as people may type it.
        await SecondStepAsync(await TicketAsync(email), codes[0].ToLowerInvariant(), HttpStatusCode.OK);
        await SecondStepAsync(await TicketAsync(email), codes[0], HttpStatusCode.Unauthorized);

        Assert.Equal(TwoFactor.RecoveryCodeCount - 1, (await StatusAsync(token)).RecoveryCodesLeft);
    }

    [Fact]
    public async Task wrong_codes_lock_the_account_like_wrong_passwords()
    {
        var (email, _, key, _) = await UserWithTwoFactorAsync();
        var ticket = await TicketAsync(email);

        for (var i = 0; i < 4; i++)
        {
            await SecondStepAsync(ticket, WrongCode(key), HttpStatusCode.Unauthorized);
        }

        var (reason, _) = await RefusalAsync(await SecondStepAsync(ticket, WrongCode(key), HttpStatusCode.Forbidden));
        Assert.Equal("LockedOut", reason);

        // Even the right code is refused now.
        await SecondStepAsync(ticket, Code(key), HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task a_ticket_that_was_tampered_with_is_refused()
    {
        var (email, _, key, _) = await UserWithTwoFactorAsync();
        var ticket = await TicketAsync(email);

        var (reason, _) = await RefusalAsync(await SecondStepAsync(ticket[..^4] + "AAAA", Code(key), HttpStatusCode.Forbidden));
        Assert.Equal("TwoFactorExpired", reason);
    }

    [Fact]
    public async Task turning_it_off_needs_a_code_and_forgets_the_key()
    {
        var (email, token, key, _) = await UserWithTwoFactorAsync();
        var ticket = await TicketAsync(email);

        await PostAsync(token, "/api/account/two-factor/disable", new TwoFactorCodeRequest(WrongCode(key)), HttpStatusCode.BadRequest);
        await PostAsync(token, "/api/account/two-factor/disable", new TwoFactorCodeRequest(Code(key)), HttpStatusCode.NoContent);

        Assert.Equal(new TwoFactorStatus(false, 0, false), await StatusAsync(token));
        await LoginAsync(email, HttpStatusCode.OK);

        // A ticket from before no longer works, and setting up again gives a new key.
        await SecondStepAsync(ticket, Code(key), HttpStatusCode.Forbidden);
        var setup = (await PostAsync(token, "/api/account/two-factor/setup", null, HttpStatusCode.OK)).ReadAsJson<TwoFactorSetup>()!;
        Assert.NotEqual(key, setup.SharedKey, StringComparer.Ordinal);
    }

    [Fact]
    public async Task new_recovery_codes_replace_the_old_ones()
    {
        var (email, token, key, oldCodes) = await UserWithTwoFactorAsync();

        var newCodes = (await PostAsync(token, "/api/account/two-factor/recovery-codes", new TwoFactorCodeRequest(Code(key)), HttpStatusCode.OK))
            .ReadAsJson<RecoveryCodesResponse>()!.RecoveryCodes;

        Assert.Empty(newCodes.Intersect(oldCodes, StringComparer.Ordinal));
        await SecondStepAsync(await TicketAsync(email), oldCodes[1], HttpStatusCode.Unauthorized);
        await SecondStepAsync(await TicketAsync(email), newCodes[0], HttpStatusCode.OK);
    }

    [Fact]
    public async Task an_admin_can_turn_it_off_for_someone_who_lost_their_phone()
    {
        var (email, _, _, _) = await UserWithTwoFactorAsync();
        var configuration = _fixture.Host.Services.GetRequiredService<IConfiguration>();
        var admin = (await _fixture.Host.Scenario(s =>
        {
            s.Post.Json(new LoginRequest(configuration["DevelopmentUser:Email"]!, configuration["DevelopmentUser:Password"]!)).ToUrl("/api/auth/login");
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<LoginResponse>()!.AccessToken;

        var listed = (await _fixture.Host.Scenario(s =>
        {
            s.Get.Url($"/api/admin/users?search={Uri.EscapeDataString(email)}");
            s.WithBearerToken(admin);
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<AdminUserList>()!.Users.Single();
        Assert.True(listed.TwoFactorEnabled);

        await PostAsync(admin, $"/api/admin/users/{listed.Id}/turn-off-two-factor", null, HttpStatusCode.NoContent);

        await LoginAsync(email, HttpStatusCode.OK);
    }

    [Fact]
    public async Task with_it_required_for_admins_the_back_office_waits_until_it_is_on()
    {
        var email = NewEmail();
        await _fixture.RegisterConfirmedUserAsync(email, Password);
        using (var scope = _fixture.Host.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            await users.AddToRoleAsync((await users.FindByEmailAsync(email))!, AppRoles.Admin);
        }

        var configuration = _fixture.Host.Services.GetRequiredService<IConfiguration>();
        configuration["Accounts:RequireTwoFactorForAdmins"] = "true";
        try
        {
            var token = (await LoginAsync(email, HttpStatusCode.OK)).ReadAsJson<LoginResponse>()!.AccessToken;
            Assert.True((await StatusAsync(token)).NeededForBackOffice);
            await _fixture.Host.Scenario(s =>
            {
                s.Get.Url("/api/admin/users");
                s.WithBearerToken(token);
                s.StatusCodeShouldBe(HttpStatusCode.Forbidden);
            });

            var setup = (await PostAsync(token, "/api/account/two-factor/setup", null, HttpStatusCode.OK)).ReadAsJson<TwoFactorSetup>()!;
            await PostAsync(token, "/api/account/two-factor/enable", new TwoFactorCodeRequest(Code(setup.SharedKey)), HttpStatusCode.OK);
            Assert.False((await StatusAsync(token)).NeededForBackOffice);

            var adminToken = (await SecondStepAsync(await TicketAsync(email), Code(setup.SharedKey), HttpStatusCode.OK)).ReadAsJson<LoginResponse>()!.AccessToken;
            await _fixture.Host.Scenario(s =>
            {
                s.Get.Url("/api/admin/users");
                s.WithBearerToken(adminToken);
                s.StatusCodeShouldBeOk();
            });
        }
        finally
        {
            configuration["Accounts:RequireTwoFactorForAdmins"] = "false";
        }
    }

    [Fact]
    public async Task with_it_required_of_everyone_an_account_can_only_set_it_up()
    {
        var email = NewEmail();
        await _fixture.RegisterConfirmedUserAsync(email, Password);
        var configuration = _fixture.Host.Services.GetRequiredService<IConfiguration>();
        configuration["Accounts:RequireTwoFactor"] = "true";
        try
        {
            var token = (await LoginAsync(email, HttpStatusCode.OK)).ReadAsJson<LoginResponse>()!.AccessToken;
            Task GetAsync(string accessToken, string url, HttpStatusCode expected) => _fixture.Host.Scenario(s =>
            {
                s.Get.Url(url);
                s.WithBearerToken(accessToken);
                s.StatusCodeShouldBe(expected);
            });

            await GetAsync(token, "/api/todos", HttpStatusCode.Forbidden);
            await GetAsync(token, "/api/auth/me", HttpStatusCode.OK);
            var setup = (await PostAsync(token, "/api/account/two-factor/setup", null, HttpStatusCode.OK)).ReadAsJson<TwoFactorSetup>()!;
            await PostAsync(token, "/api/account/two-factor/enable", new TwoFactorCodeRequest(Code(setup.SharedKey)), HttpStatusCode.OK);

            var full = (await SecondStepAsync(await TicketAsync(email), Code(setup.SharedKey), HttpStatusCode.OK)).ReadAsJson<LoginResponse>()!.AccessToken;
            await GetAsync(full, "/api/todos", HttpStatusCode.OK);
        }
        finally
        {
            configuration["Accounts:RequireTwoFactor"] = "false";
        }
    }

    [Fact]
    public async Task changing_the_email_needs_a_code_as_well_as_the_password()
    {
        var (_, token, key, codes) = await UserWithTwoFactorAsync();

        Task<IScenarioResult> ChangeAsync(string? code, HttpStatusCode expected) => _fixture.Host.Scenario(s =>
        {
            s.Put.Json(new UpdateProfileRequest(NewEmail(), null, Password, code)).ToUrl("/api/account/profile");
            s.WithBearerToken(token);
            s.StatusCodeShouldBe(expected);
        });

        Assert.True((await ChangeAsync(null, HttpStatusCode.BadRequest)).ReadAsJson<Microsoft.AspNetCore.Mvc.ValidationProblemDetails>()!.Errors.ContainsKey(TwoFactor.TwoFactorCodeField));
        await ChangeAsync(WrongCode(key), HttpStatusCode.BadRequest);
        await ChangeAsync(Code(key), HttpStatusCode.OK);
        // A recovery code works too.
        await ChangeAsync(codes[0], HttpStatusCode.OK);
    }

    [Fact]
    public async Task deleting_the_account_needs_a_code_as_well_as_the_password()
    {
        var (email, token, key, _) = await UserWithTwoFactorAsync();

        await PostAsync(token, "/api/account/delete", new DeleteAccountRequest(Password), HttpStatusCode.BadRequest);
        await PostAsync(token, "/api/account/delete", new DeleteAccountRequest(Password, WrongCode(key)), HttpStatusCode.BadRequest);
        await PostAsync(token, "/api/account/delete", new DeleteAccountRequest(Password, Code(key)), HttpStatusCode.NoContent);
        await LoginAsync(email, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task turning_it_on_and_off_is_emailed()
    {
        var email = NewEmail();
        await _fixture.RegisterConfirmedUserAsync(email, Password);
        var token = (await LoginAsync(email, HttpStatusCode.OK)).ReadAsJson<LoginResponse>()!.AccessToken;
        var setup = (await PostAsync(token, "/api/account/two-factor/setup", null, HttpStatusCode.OK)).ReadAsJson<TwoFactorSetup>()!;

        await _fixture.Host.ExecuteAndWaitAsync(() =>
            PostAsync(token, "/api/account/two-factor/enable", new TwoFactorCodeRequest(Code(setup.SharedKey)), HttpStatusCode.OK));
        await _fixture.Host.ExecuteAndWaitAsync(() =>
            PostAsync(token, "/api/account/two-factor/recovery-codes", new TwoFactorCodeRequest(Code(setup.SharedKey)), HttpStatusCode.OK));
        await _fixture.Host.ExecuteAndWaitAsync(() =>
            PostAsync(token, "/api/account/two-factor/disable", new TwoFactorCodeRequest(Code(setup.SharedKey)), HttpStatusCode.NoContent));

        Assert.Equal(
            ["Two-factor authentication is on", "You have new recovery codes", "Two-factor authentication was turned off"],
            _fixture.Emails.SentTo(email).Select(m => m.Subject)
                .Where(s => !s.StartsWith("Confirm", StringComparison.Ordinal) && s != "A new sign-in to your account"),
            StringComparer.Ordinal);
    }

    [Fact]
    public async Task the_data_export_says_whether_it_is_on_but_not_the_secrets()
    {
        var (_, token, key, codes) = await UserWithTwoFactorAsync();

        var export = await (await _fixture.Host.Scenario(s =>
        {
            s.Get.Url("/api/account/export");
            s.WithBearerToken(token);
            s.StatusCodeShouldBeOk();
        })).ReadAsTextAsync();

        Assert.Contains("\"twoFactorEnabled\": true", export, StringComparison.Ordinal);
        Assert.DoesNotContain(key.Replace(" ", string.Empty, StringComparison.Ordinal), export, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(codes[0], export, StringComparison.Ordinal);
    }
}
