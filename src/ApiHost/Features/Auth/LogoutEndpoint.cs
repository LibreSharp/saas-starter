using ApiHost.Identity;
using Microsoft.AspNetCore.Http.HttpResults;
using Wolverine.Http;

namespace ApiHost.Features.Auth;

// RefreshToken: from a mobile or desktop app. Browsers leave it out and send the
// X-Refresh-Token-Cookie header, and their cookie is deleted (see RefreshTokenCookie).
public record LogoutRequest(string? RefreshToken = null);

public static class LogoutEndpoint
{
    [WolverinePost("/api/auth/logout")]
    public static async Task<NoContent> Post(
        LogoutRequest request,
        HttpContext httpContext,
        IRefreshTokenStore refreshTokenStore,
        CancellationToken cancellationToken)
    {
        var presented = RefreshTokenCookie.Read(httpContext, request.RefreshToken);
        var existing = presented is null
            ? null
            : await refreshTokenStore.FindByHashAsync(JwtTokenService.HashToken(presented), cancellationToken);
        // The whole session: it can hold a second token for a moment, after two refreshes at once.
        if (existing is not null)
        {
            await refreshTokenStore.RevokeSessionsAsync(existing.UserId, token => token.SessionKey() == existing.SessionKey(), cancellationToken);
        }

        if (RefreshTokenCookie.IsRequested(httpContext))
        {
            RefreshTokenCookie.Delete(httpContext);
        }

        return TypedResults.NoContent();
    }
}
