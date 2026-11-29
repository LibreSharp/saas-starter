using ApiHost.Identity;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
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
    public static async Task<Results<Ok<LoginResponse>, UnauthorizedHttpResult, ProblemHttpResult>> Post(
        TwoFactorLoginRequest request,
        UserManager<ApplicationUser> userManager,
        TwoFactorTickets twoFactorTickets,
        TokenIssuer tokenIssuer,
        CancellationToken cancellationToken)
    {
        var user = await twoFactorTickets.ReadAsync(request.Ticket, userManager);
        if (user is null || !await userManager.GetTwoFactorEnabledAsync(user))
        {
            return LoginProblems.TwoFactorExpired();
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            return LoginProblems.LockedOut(user);
        }

        if (!await userManager.VerifyTwoFactorCodeAsync(user, request.Code))
        {
            await userManager.AccessFailedAsync(user);
            return await userManager.IsLockedOutAsync(user) ? LoginProblems.LockedOut(user) : TypedResults.Unauthorized();
        }

        await userManager.ResetAccessFailedCountAsync(user);
        return TypedResults.Ok(await tokenIssuer.IssueAsync(user, cancellationToken));
    }
}
