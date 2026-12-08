using ApiHost.Localization;
using ApiHost.Identity;
using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Wolverine;
using Wolverine.Http;

namespace ApiHost.Features.Auth;

public record LoginRequest(string Email, string Password);

public static class LoginEndpoint
{
    [EnableRateLimiting(AuthRateLimiting.Policy)]
    [WolverinePost("/api/auth/login")]
    public static async Task<(Results<Ok<LoginResponse>, UnauthorizedHttpResult, ProblemHttpResult>, OutgoingMessages)> Post(
        LoginRequest request,
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        TokenIssuer tokenIssuer,
        TwoFactorTickets twoFactorTickets,
        KnownDevices knownDevices,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var (user, refused) = await CheckPasswordAsync(request, userManager, signInManager, twoFactorTickets);
        if (user is null)
        {
            return (refused!, []);
        }

        // An email if this device hasn't signed in to the account before (Identity/KnownDevices.cs).
        var newDevice = knownDevices.SignedIn(user, httpContext);
        return (TypedResults.Ok(await tokenIssuer.IssueAsync(user, cancellationToken)), newDevice is null ? [] : [newDevice]);
    }

    // The user, when the password is right and nothing more is needed; otherwise why not.
    private static async Task<(ApplicationUser? User, Results<Ok<LoginResponse>, UnauthorizedHttpResult, ProblemHttpResult>? Refused)> CheckPasswordAsync(
        LoginRequest request,
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        TwoFactorTickets twoFactorTickets)
    {
        var user = await userManager.FindByEmailAsync(request.Email);
        if (user is null)
        {
            return (null, TypedResults.Unauthorized());
        }

        // Identity's sign-in checks, without its cookie: the email must be confirmed
        // (SignIn.RequireConfirmedEmail), the account must not be locked out, and then the
        // password must match. A wrong password counts towards a lockout (lockoutOnFailure).
        var result = await signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            // With two-factor on, the password alone isn't enough: a code is needed too, sent with
            // this ticket to POST /api/auth/two-factor (Identity/TwoFactor.cs).
            return await userManager.GetTwoFactorEnabledAsync(user)
                ? (null, LoginProblems.TwoFactorRequired(twoFactorTickets.Create(user)))
                : (user, null);
        }

        // While locked out, no password is checked and anyone is told so (Identity's behaviour;
        // registration reveals which emails have accounts anyway).
        if (result.IsLockedOut)
        {
            return (null, LoginProblems.LockedOut(user));
        }

        // An unconfirmed email is refused before the password is checked. Say so only to someone
        // who knows the password, and count a wrong one towards a lockout like any other.
        if (result.IsNotAllowed)
        {
            if (await userManager.IsLockedOutAsync(user))
            {
                return (null, LoginProblems.LockedOut(user));
            }

            if (await userManager.CheckPasswordAsync(user, request.Password))
            {
                return (null, LoginProblems.EmailNotConfirmed());
            }

            await userManager.AccessFailedAsync(user);
        }

        return (null, TypedResults.Unauthorized());
    }
}

// Why a login was refused, as 403 ProblemDetails with a "reason" the client can act on.
public static class LoginProblems
{
    public const string ReasonKey = "reason";
    public const string TwoFactorTicketKey = "twoFactorTicket";

    // The password was right; now a code from the authenticator app (or a recovery code).
    public static ProblemHttpResult TwoFactorRequired(string ticket) => Refused(
        "TwoFactorRequired", "Enter the code from your authenticator app.", (TwoFactorTicketKey, ticket));

    // The ticket from the first step expired (after five minutes) or no longer applies.
    public static ProblemHttpResult TwoFactorExpired() => Refused(
        "TwoFactorExpired", "That took too long, or your account changed. Please log in again.");

    public static ProblemHttpResult EmailNotConfirmed() => Refused(
        "EmailNotConfirmed", "Confirm your email address first: open the link in the email we sent you.");

    public static ProblemHttpResult LockedOut(ApplicationUser user)
    {
        if (user.IsLockedByAdmin())
        {
            return Refused("LockedOut", "This account has been locked. Contact us if you think this is a mistake.");
        }

        var minutes = Math.Max(1, (int)Math.Ceiling(((user.LockoutEnd ?? DateTimeOffset.UtcNow) - DateTimeOffset.UtcNow).TotalMinutes));
        return Refused("LockedOut", minutes == 1
            ? Texts.T("Too many failed attempts: this account is locked. Try again in 1 minute, or reset your password.")
            : Texts.T("Too many failed attempts: this account is locked. Try again in {0} minutes, or reset your password.", minutes));
    }

    private static ProblemHttpResult Refused(string reason, string title, params (string Key, object? Value)[] more)
    {
        var extensions = new Dictionary<string, object?>(StringComparer.Ordinal) { [ReasonKey] = reason };
        foreach (var (key, value) in more)
        {
            extensions[key] = value;
        }

        return TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden, title: Texts.T(title), extensions: extensions);
    }
}
