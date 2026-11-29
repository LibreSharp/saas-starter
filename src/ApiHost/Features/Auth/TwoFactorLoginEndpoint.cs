using ApiHost.Identity;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Wolverine;
using Wolverine.Http;

namespace ApiHost.Features.Auth;

// Ticket: from the first step (a 403 "TwoFactorRequired" from login, or the Google/GitHub
// callback). Code: from the authenticator app, or a recovery code.
public record TwoFactorLoginRequest(string Ticket, string Code);

public static class TwoFactorLoginEndpoint
{
    // The second step of signing in with two-factor authentication on (Identity/TwoFactor.cs).
    // A wrong code counts towards a lockout, like a wrong password.
    [EnableRateLimiting(AuthRateLimiting.Policy)]
    [WolverinePost("/api/auth/two-factor")]
    public static async Task<(Results<Ok<LoginResponse>, UnauthorizedHttpResult, ProblemHttpResult>, OutgoingMessages)> Post(
        TwoFactorLoginRequest request,
        UserManager<ApplicationUser> userManager,
        TwoFactorTickets twoFactorTickets,
        TokenIssuer tokenIssuer,
        KnownDevices knownDevices,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var (user, refused) = await CheckCodeAsync(request, userManager, twoFactorTickets);
        if (user is null)
        {
            return (refused!, []);
        }

        var newDevice = knownDevices.SignedIn(user, httpContext);
        return (TypedResults.Ok(await tokenIssuer.IssueAsync(user, cancellationToken)), newDevice is null ? [] : [newDevice]);
    }

    private static async Task<(ApplicationUser? User, Results<Ok<LoginResponse>, UnauthorizedHttpResult, ProblemHttpResult>? Refused)> CheckCodeAsync(
        TwoFactorLoginRequest request, UserManager<ApplicationUser> userManager, TwoFactorTickets twoFactorTickets)
    {
        var user = await twoFactorTickets.ReadAsync(request.Ticket, userManager);
        if (user is null || !await userManager.GetTwoFactorEnabledAsync(user))
        {
            return (null, LoginProblems.TwoFactorExpired());
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            return (null, LoginProblems.LockedOut(user));
        }

        if (!await userManager.VerifyTwoFactorCodeAsync(user, request.Code))
        {
            await userManager.AccessFailedAsync(user);
            return (null, await userManager.IsLockedOutAsync(user) ? LoginProblems.LockedOut(user) : TypedResults.Unauthorized());
        }

        await userManager.ResetAccessFailedCountAsync(user);
        return (user, null);
    }
}
