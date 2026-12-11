using ApiHost.Identity;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Wolverine.Http;

namespace ApiHost.Features.Account;

// UserAgent: the browser's description of itself when the session started (the client turns it
// into "Chrome on Windows"). LastActiveAt: when its tokens were last refreshed. Current: this one.
public record SessionSummary(Guid Id, string? UserAgent, DateTimeOffset StartedAt, DateTimeOffset LastActiveAt, bool Current);

// Password: if the account has one. TwoFactorCode: if two-factor authentication is on.
public record EndSessionsRequest(string? Password = null, string? TwoFactorCode = null);

// Settings → Sessions: where the user is signed in, and signing out one session or every other.
// A session is one sign-in on one device; its refresh tokens are replaced as they're used, but
// keep its ID (RefreshToken.SessionId). Signing a session out revokes its refresh token, so it
// ends when its access token expires (Jwt:AccessTokenLifetimeMinutes). Both ask the user to
// confirm it's them (TwoFactor.ConfirmItsYouAsync), so a stolen session can't sign them out.
public static class SessionEndpoints
{
    [Authorize]
    [WolverineGet("/api/account/sessions")]
    public static async Task<Ok<IReadOnlyList<SessionSummary>>> List(
        ClaimsPrincipal principal, IRefreshTokenStore refreshTokens, CancellationToken cancellationToken)
    {
        var current = principal.GetSessionId();
        var tokens = await refreshTokens.ListActiveForUserAsync(principal.GetUserId(), cancellationToken);
        IReadOnlyList<SessionSummary> sessions = [.. tokens
            .GroupBy(t => t.SessionKey())
            .Select(session =>
            {
                var latest = session.MaxBy(t => t.CreatedAtUtc)!;
                return new SessionSummary(session.Key, latest.UserAgent, latest.SessionStart(), latest.CreatedAtUtc, session.Key == current);
            })
            .OrderByDescending(s => s.Current)
            .ThenByDescending(s => s.LastActiveAt)];
        return TypedResults.Ok(sessions);
    }

    [Authorize]
    [EnableRateLimiting(AuthRateLimiting.Policy)]
    [WolverinePost("/api/account/sessions/{id}/sign-out")]
    public static async Task<Results<NoContent, NotFound, UnauthorizedHttpResult, ValidationProblem>> SignOut(
        Guid id, EndSessionsRequest request, ClaimsPrincipal principal, UserManager<ApplicationUser> userManager,
        IRefreshTokenStore refreshTokens, CancellationToken cancellationToken)
    {
        var userId = principal.GetUserId();
        var tokens = await refreshTokens.ListActiveForUserAsync(userId, cancellationToken);
        if (!tokens.Any(t => t.SessionKey() == id))
        {
            return TypedResults.NotFound();
        }

        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        if (await userManager.ConfirmItsYouAsync(user, request.Password, request.TwoFactorCode, nameof(EndSessionsRequest.Password)) is { } problem)
        {
            return problem;
        }

        await refreshTokens.RevokeSessionsAsync(userId, t => t.SessionKey() == id, cancellationToken);
        return TypedResults.NoContent();
    }

    // "Sign out everywhere else": every session but this one.
    [Authorize]
    [EnableRateLimiting(AuthRateLimiting.Policy)]
    [WolverinePost("/api/account/sessions/sign-out-others")]
    public static async Task<Results<NoContent, UnauthorizedHttpResult, ValidationProblem>> SignOutOthers(
        EndSessionsRequest request, ClaimsPrincipal principal, UserManager<ApplicationUser> userManager,
        IRefreshTokenStore refreshTokens, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(principal.GetUserId());
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        if (await userManager.ConfirmItsYouAsync(user, request.Password, request.TwoFactorCode, nameof(EndSessionsRequest.Password)) is { } problem)
        {
            return problem;
        }

        var current = principal.GetSessionId();
        await refreshTokens.RevokeSessionsAsync(user.Id, t => t.SessionKey() != current, cancellationToken);
        return TypedResults.NoContent();
    }
}
