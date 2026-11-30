using System.Net;
using Alba;
using ApiHost.Features.Auth;
using ApiHost.Identity;
using Microsoft.AspNetCore.Mvc;

namespace ApiHost.Tests;

// Identity only (excluded otherwise by template.json): what a new password must be
// (Identity/CommonPasswords.cs and ConfigureIdentity): 8 characters of any kind, not one of the
// most common, and not made from the email or the app's name.
[Collection("api")]
public class PasswordRulesTests(AppFixture fixture)
{
    private static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

    private async Task<ValidationProblemDetails?> RegisterAsync(string email, string password, HttpStatusCode expected)
    {
        var result = await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new RegisterRequest(email, password)).ToUrl("/api/auth/register");
            s.StatusCodeShouldBe(expected);
        });
        return expected == HttpStatusCode.BadRequest ? result.ReadAsJson<ValidationProblemDetails>() : null;
    }

    [Theory]
    [InlineData("all lower case words")]
    [InlineData("90817263544536271809")]
    [InlineData("пароль-без-правил")]
    public async Task any_password_of_8_characters_or_more_will_do(string password)
        => await RegisterAsync(NewEmail(), password, HttpStatusCode.Created);

    [Fact]
    public async Task a_password_of_64_characters_or_more_is_accepted_as_it_is()
        => await RegisterAsync(NewEmail(), new string('x', 40) + " and some more words to go", HttpStatusCode.Created);

    [Fact]
    public async Task a_password_shorter_than_8_characters_is_refused()
    {
        var problem = await RegisterAsync(NewEmail(), "a1B2c3!", HttpStatusCode.BadRequest);
        Assert.True(problem!.Errors.ContainsKey("PasswordTooShort"));
    }

    [Theory]
    [InlineData("password1")]
    [InlineData("Password1")]
    [InlineData("QWERTYUIOP")]
    [InlineData("iloveyou2")]
    public async Task a_common_password_is_refused_in_any_case(string password)
    {
        var problem = await RegisterAsync(NewEmail(), password, HttpStatusCode.BadRequest);
        Assert.True(problem!.Errors.ContainsKey(CommonPasswordValidator.CommonErrorCode));
    }

    [Fact]
    public async Task a_password_made_from_the_email_or_the_apps_name_is_refused()
    {
        var name = $"jane{Guid.NewGuid():N}"[..12];
        var email = $"{name}@example.com";

        var fromEmail = await RegisterAsync(email, $"{name}2024!", HttpStatusCode.BadRequest);
        Assert.True(fromEmail!.Errors.ContainsKey(CommonPasswordValidator.ContextErrorCode));

        var fromAppName = await RegisterAsync(email, $"{CommonPasswordValidator.AppName}2024!", HttpStatusCode.BadRequest);
        Assert.True(fromAppName!.Errors.ContainsKey(CommonPasswordValidator.ContextErrorCode));

        // A long passphrase that only contains the name is fine.
        await RegisterAsync(email, $"my {CommonPasswordValidator.AppName} passphrase is long", HttpStatusCode.Created);
    }

    [Fact]
    public void the_context_words_include_configured_ones_and_skip_short_ones()
    {
        var words = CommonPasswordValidator.ContextWords("jo@example.com", ["Acme", "AB"]).ToList();

        Assert.Contains("jo@example.com", words, StringComparer.Ordinal);
        Assert.Contains("acme", words, StringComparer.Ordinal);
        Assert.DoesNotContain("jo", words, StringComparer.Ordinal);
        Assert.DoesNotContain("ab", words, StringComparer.Ordinal);
        Assert.True(CommonPasswordValidator.IsMostlyContext("ACME-1234", words, 8));
        Assert.False(CommonPasswordValidator.IsMostlyContext("acme rocket fuel", words, 8));
    }
}
