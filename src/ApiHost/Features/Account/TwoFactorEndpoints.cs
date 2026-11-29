using ApiHost.Identity;
using ApiHost.Identity.Email;
using System.Security.Claims;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Wolverine;
using Wolverine.Http;

namespace ApiHost.Features.Account;

// NeededForBackOffice: an admin who must turn it on before the back office lets them in
// (Accounts:RequireTwoFactorForAdmins).
public record TwoFactorStatus(bool Enabled, int RecoveryCodesLeft, bool NeededForBackOffice);

// SharedKey: for typing into an app that can't scan; AuthenticatorUri: for the QR code.
public record TwoFactorSetup(string SharedKey, string AuthenticatorUri);

public record TwoFactorCodeRequest(string Code);

public class TwoFactorCodeRequestValidator : AbstractValidator<TwoFactorCodeRequest>
{
    public TwoFactorCodeRequestValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(20);
    }
}

public record RecoveryCodesResponse(IReadOnlyList<string> RecoveryCodes);

// Two-factor authentication in Settings (Identity/TwoFactor.cs): set up an authenticator app,
// turn it off, and get new recovery codes. Changing it needs a current code, so someone using a
// session left open can't turn it off. Each change is emailed to the user (SecurityNotices.cs).
public static class TwoFactorEndpoints
{
    private const string WrongCode = "That code didn't work. Check the time on your phone is right, and try the newest code.";

    [Authorize]
    [WolverineGet("/api/account/two-factor")]
    public static async Task<Results<Ok<TwoFactorStatus>, UnauthorizedHttpResult>> Get(
        ClaimsPrincipal principal, UserManager<ApplicationUser> userManager, IOptionsSnapshot<AccountOptions> accountOptions)
    {
        var user = await userManager.FindByIdAsync(principal.GetUserId());
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        var enabled = await userManager.GetTwoFactorEnabledAsync(user);
        return TypedResults.Ok(new TwoFactorStatus(
            enabled,
            enabled ? await userManager.CountRecoveryCodesAsync(user) : 0,
            await userManager.AdminNeedsTwoFactorAsync(user, await userManager.GetRolesAsync(user), accountOptions.Value)));
    }

    // A new key for the authenticator app; replaces any key from an unfinished setup.
    [Authorize]
    [WolverinePost("/api/account/two-factor/setup")]
    public static async Task<Results<Ok<TwoFactorSetup>, UnauthorizedHttpResult, ValidationProblem>> Setup(
        ClaimsPrincipal principal, UserManager<ApplicationUser> userManager, IOptionsSnapshot<AccountOptions> accountOptions)
    {
        var user = await userManager.FindByIdAsync(principal.GetUserId());
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        if (await userManager.GetTwoFactorEnabledAsync(user))
        {
            return IdentityResultExtensions.ValidationProblem("TwoFactor", "Two-factor authentication is already on. Turn it off first to use another app.");
        }

        var reset = await userManager.ResetAuthenticatorKeyAsync(user);
        if (!reset.Succeeded)
        {
            return reset.ToValidationProblem();
        }

        var key = (await userManager.GetAuthenticatorKeyAsync(user))!;
        return TypedResults.Ok(new TwoFactorSetup(
            TwoFactor.FormatKey(key),
            TwoFactor.AuthenticatorUri(accountOptions.Value.TwoFactorIssuer, user.Email ?? user.Id, key)));
    }

    // Finishes the setup with a code from the app, and returns the recovery codes (shown once).
    [Authorize]
    [EnableRateLimiting(AuthRateLimiting.Policy)]
    [WolverinePost("/api/account/two-factor/enable")]
    public static async Task<(Results<Ok<RecoveryCodesResponse>, UnauthorizedHttpResult, ValidationProblem>, OutgoingMessages)> Enable(
        TwoFactorCodeRequest request, ClaimsPrincipal principal, UserManager<ApplicationUser> userManager, IConfiguration configuration, HttpContext httpContext)
    {
        var result = await EnableAsync(request, principal, userManager);
        return (result, Notice(result.Result is IStatusCodeHttpResult { StatusCode: 200 }, principal, SecurityChange.TwoFactorTurnedOn, configuration, httpContext));
    }

    private static async Task<Results<Ok<RecoveryCodesResponse>, UnauthorizedHttpResult, ValidationProblem>> EnableAsync(
        TwoFactorCodeRequest request, ClaimsPrincipal principal, UserManager<ApplicationUser> userManager)
    {
        var user = await userManager.FindByIdAsync(principal.GetUserId());
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        if (await userManager.GetTwoFactorEnabledAsync(user))
        {
            return IdentityResultExtensions.ValidationProblem("TwoFactor", "Two-factor authentication is already on.");
        }

        if (await userManager.GetAuthenticatorKeyAsync(user) is null)
        {
            return IdentityResultExtensions.ValidationProblem("TwoFactor", "Start the setup first.");
        }

        var code = request.Code.Replace(" ", string.Empty, StringComparison.Ordinal);
        if (!await userManager.VerifyTwoFactorTokenAsync(user, userManager.Options.Tokens.AuthenticatorTokenProvider, code))
        {
            return IdentityResultExtensions.ValidationProblem("Code", WrongCode);
        }

        var enabled = await userManager.SetTwoFactorEnabledAsync(user, true);
        if (!enabled.Succeeded)
        {
            return enabled.ToValidationProblem();
        }

        return TypedResults.Ok(await GenerateRecoveryCodesAsync(userManager, user));
    }

    // With a code from the app or a recovery code. Forgets the key and the recovery codes.
    [Authorize]
    [EnableRateLimiting(AuthRateLimiting.Policy)]
    [WolverinePost("/api/account/two-factor/disable")]
    public static async Task<(Results<NoContent, UnauthorizedHttpResult, ValidationProblem>, OutgoingMessages)> Disable(
        TwoFactorCodeRequest request, ClaimsPrincipal principal, UserManager<ApplicationUser> userManager, IConfiguration configuration, HttpContext httpContext)
    {
        var user = await userManager.FindByIdAsync(principal.GetUserId());
        if (user is null)
        {
            return (TypedResults.Unauthorized(), []);
        }

        if (!await userManager.GetTwoFactorEnabledAsync(user))
        {
            return (TypedResults.NoContent(), []);
        }

        if (!await userManager.VerifyTwoFactorCodeAsync(user, request.Code))
        {
            return (IdentityResultExtensions.ValidationProblem("Code", WrongCode), []);
        }

        var result = await userManager.TurnOffTwoFactorAsync(user);
        return result.Succeeded
            ? (TypedResults.NoContent(), Notice(true, principal, SecurityChange.TwoFactorTurnedOff, configuration, httpContext))
            : (result.ToValidationProblem(), []);
    }

    // New recovery codes, which replace the old ones (used or not).
    [Authorize]
    [EnableRateLimiting(AuthRateLimiting.Policy)]
    [WolverinePost("/api/account/two-factor/recovery-codes")]
    public static async Task<(Results<Ok<RecoveryCodesResponse>, UnauthorizedHttpResult, ValidationProblem>, OutgoingMessages)> NewRecoveryCodes(
        TwoFactorCodeRequest request, ClaimsPrincipal principal, UserManager<ApplicationUser> userManager, IConfiguration configuration, HttpContext httpContext)
    {
        var result = await NewRecoveryCodesAsync(request, principal, userManager);
        return (result, Notice(result.Result is IStatusCodeHttpResult { StatusCode: 200 }, principal, SecurityChange.RecoveryCodesReplaced, configuration, httpContext));
    }

    private static async Task<Results<Ok<RecoveryCodesResponse>, UnauthorizedHttpResult, ValidationProblem>> NewRecoveryCodesAsync(
        TwoFactorCodeRequest request, ClaimsPrincipal principal, UserManager<ApplicationUser> userManager)
    {
        var user = await userManager.FindByIdAsync(principal.GetUserId());
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        if (!await userManager.GetTwoFactorEnabledAsync(user))
        {
            return IdentityResultExtensions.ValidationProblem("TwoFactor", "Two-factor authentication is off.");
        }

        if (!await userManager.VerifyTwoFactorCodeAsync(user, request.Code))
        {
            return IdentityResultExtensions.ValidationProblem("Code", WrongCode);
        }

        return TypedResults.Ok(await GenerateRecoveryCodesAsync(userManager, user));
    }

    private static OutgoingMessages Notice(bool changed, ClaimsPrincipal principal, SecurityChange change, IConfiguration configuration, HttpContext httpContext)
        => changed ? [new SendSecurityNotice(principal.GetUserId(), change, ClientUrl.For(configuration, httpContext))] : [];

    private static async Task<RecoveryCodesResponse> GenerateRecoveryCodesAsync(UserManager<ApplicationUser> userManager, ApplicationUser user)
        => new([.. await userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, TwoFactor.RecoveryCodeCount) ?? []]);
}
