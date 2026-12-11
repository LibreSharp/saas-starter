using ApiHost.Identity;
using ApiHost.Security;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Wolverine.Http;

namespace ApiHost.Features.Auth;

// RefreshToken: from a mobile or desktop app, which keeps it itself. Browsers leave it out and
// send the X-Refresh-Token-Cookie header instead (see RefreshTokenCookie).
#if (Saas)
// OrganisationId: the organisation the caller is working in. Each browser tab can work in a
// different one while sharing the cookie, so a tab says which it wants; it's used if the user is
// still a member, and otherwise the session moves to another of theirs.
public record RefreshRequest(string? RefreshToken = null, Guid? OrganisationId = null);
#else
public record RefreshRequest(string? RefreshToken = null);
#endif

public record RefreshResponse(string AccessToken, string? RefreshToken, DateTimeOffset ExpiresAtUtc);

public static class RefreshEndpoint
{
    [WolverinePost("/api/auth/refresh")]
    public static async Task<Results<Ok<RefreshResponse>, UnauthorizedHttpResult>> Post(
        RefreshRequest request,
        HttpContext httpContext,
        UserManager<ApplicationUser> userManager,
        TokenIssuer tokenIssuer,
        IRefreshTokenStore refreshTokenStore,
        IOptions<JwtOptions> jwtOptions,
        TimeProvider clock,
        ILogger<SecurityEvents> logger,
        CancellationToken cancellationToken)
    {
        var presented = RefreshTokenCookie.Read(httpContext, request.RefreshToken);
        var existing = presented is null
            ? null
            : await refreshTokenStore.FindByHashAsync(JwtTokenService.HashToken(presented), cancellationToken);

        if (existing is null)
        {
            return Unauthorized(httpContext);
        }

        // The token this refresh replaces, or null for a second refresh with the same token
        // within the grace period.
        RefreshToken? replacing = existing;
        if (existing.ReplacedByTokenHash is not null)
        {
            // Already rotated away (replaced by a newer one). Moments ago: two tabs refreshed at
            // once, or an app lost the response to its refresh and is trying again. Give this
            // caller new tokens too, leaving the old token as it is (moving its revoke time would
            // keep the window open for ever).
            var grace = TimeSpan.FromSeconds(jwtOptions.Value.RefreshTokenReuseGraceSeconds);
            var now = clock.GetUtcNow();
            if (existing.RevokedAtUtc + grace > now && existing.ExpiresAtUtc > now)
            {
                if (!await SessionGoesOnAsync(refreshTokenStore, existing, cancellationToken))
                {
                    return Unauthorized(httpContext);
                }

                replacing = null;
            }
            else
            {
                // Long after: someone may have copied it, so treat it as compromised and revoke
                // all the user's tokens.
                await refreshTokenStore.RevokeAllForUserAsync(existing.UserId, cancellationToken);
                SecurityEvents.RefreshTokenReused(logger, existing.UserId);
                return Unauthorized(httpContext);
            }
        }
        else if (!existing.IsActive)
        {
            // Revoked without a replacement (logout, password change or reset) or expired: refuse
            // it, but don't sign out the user's other sessions.
            return Unauthorized(httpContext);
        }

        // A locked-out account (failed logins, or locked by an admin) gets no new access tokens,
        // so its sessions end within one access token lifetime.
        var user = await userManager.FindByIdAsync(existing.UserId);
        if (user is null || await userManager.IsLockedOutAsync(user))
        {
            return Unauthorized(httpContext);
        }

        // New tokens for the same session; the old refresh token is revoked as replaced.
#if (Saas)
        var tokens = await tokenIssuer.IssueAsync(user, replacing, request.OrganisationId ?? existing.OrganisationId, cancellationToken, continuing: existing);
#else
        var tokens = await tokenIssuer.IssueAsync(user, replacing, cancellationToken, continuing: existing);
#endif
        return TypedResults.Ok(new RefreshResponse(tokens.AccessToken, tokens.RefreshToken, tokens.ExpiresAtUtc));
    }

    // The grace period is only for a session that goes on. After logging out, a password change or
    // reset, or an admin's End sessions, a token replaced moments before must not start it again.
    private static async Task<bool> SessionGoesOnAsync(IRefreshTokenStore store, RefreshToken token, CancellationToken cancellationToken)
        => (await store.ListActiveForUserAsync(token.UserId, cancellationToken)).Any(live => live.SessionKey() == token.SessionKey());

    // A browser whose session has ended loses its cookie too.
    private static UnauthorizedHttpResult Unauthorized(HttpContext httpContext)
    {
        if (RefreshTokenCookie.IsRequested(httpContext))
        {
            RefreshTokenCookie.Delete(httpContext);
        }

        return TypedResults.Unauthorized();
    }
}
