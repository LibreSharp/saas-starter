#if (Saas)
using ApiHost.Organisations;
#endif
using ApiHost.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace ApiHost.Identity;

// The tokens every way of logging in returns (LoginEndpoint, RefreshEndpoint, ...). RefreshToken
// is null when the request asked for it in a cookie instead (browsers; see RefreshTokenCookie).
public record LoginResponse(string AccessToken, string? RefreshToken, DateTimeOffset ExpiresAtUtc);

// Signs a user in: creates a new access token and a new stored refresh token. Used by every way
// of logging in, by change password (which ends every other session first), and to refresh a
// session's tokens.
public class TokenIssuer(
    UserManager<ApplicationUser> userManager,
    JwtTokenService tokenService,
    IRefreshTokenStore refreshTokenStore,
    IHttpContextAccessor httpContextAccessor,
#if (Saas)
    OrganisationAccess organisations,
#endif
    IOptionsSnapshot<AccountOptions> accountOptions,
    ILogger<SecurityEvents> logger)
{
    // A new session.
    public Task<LoginResponse> IssueAsync(ApplicationUser user, CancellationToken cancellationToken)
#if (Saas)
        => IssueAsync(user, replacing: null, organisationId: null, cancellationToken);
#else
        => IssueAsync(user, replacing: null, cancellationToken);
#endif

    // replacing: the refresh token that the new one replaces in the same session (rotation); it
    // is revoked, and remembered as replaced so that reusing it is detected (RefreshEndpoint).
    // continuing: a token of the same session that isn't revoked (a second refresh in the grace
    // period). Either way the new token stays in that session.
#if (Saas)
    // organisationId: the organisation to work in, when switching. Otherwise the session keeps
    // its organisation, or a new session starts in the one the user used last.
    public async Task<LoginResponse> IssueAsync(
        ApplicationUser user, RefreshToken? replacing, Guid? organisationId, CancellationToken cancellationToken, RefreshToken? continuing = null)
#else
    public async Task<LoginResponse> IssueAsync(
        ApplicationUser user, RefreshToken? replacing, CancellationToken cancellationToken, RefreshToken? continuing = null)
#endif
    {
        var session = replacing ?? continuing;
        var httpContext = httpContextAccessor.HttpContext;

        // An email listed in Accounts:AdminEmails that registered after startup.
        await userManager.MakeAdminIfConfiguredAsync(user, accountOptions.Value);

        var roles = await userManager.GetRolesAsync(user);
#if (Saas)
        var hasTwoFactor = await userManager.IsTwoFactorProtectedAsync(user);
#endif
        if (await userManager.AdminNeedsTwoFactorAsync(user, roles, accountOptions.Value))
        {
            roles = [.. roles.Where(role => role != AppRoles.Admin)];
        }

        var needsSetup = await userManager.NeedsTwoFactorSetupAsync(user, accountOptions.Value);

        var sessionId = session is null ? Guid.NewGuid() : session.SessionKey();
#if (Saas)
        var organisation = await organisations.ChooseAsync(user, organisationId ?? replacing?.OrganisationId, hasTwoFactor, cancellationToken);
        var (accessToken, expiresAtUtc) = tokenService.CreateAccessToken(user, roles, sessionId, organisation, hasTwoFactor, needsSetup);
#else
        var (accessToken, expiresAtUtc) = tokenService.CreateAccessToken(user, roles, sessionId, needsSetup);
#endif

        var refreshTokenPlaintext = JwtTokenService.GenerateRefreshTokenPlaintext();
        var refreshTokenHash = JwtTokenService.HashToken(refreshTokenPlaintext);
        var sessionStartedAtUtc = session is null ? DateTimeOffset.UtcNow : session.SessionStart();
        var refreshTokenExpiresAtUtc = tokenService.RefreshTokenExpiry(sessionStartedAtUtc);
        await refreshTokenStore.StoreAsync(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = refreshTokenHash,
            CreatedAtUtc = DateTimeOffset.UtcNow,
            ExpiresAtUtc = refreshTokenExpiresAtUtc,
            SessionId = sessionId,
            SessionStartedAtUtc = sessionStartedAtUtc,
            UserAgent = session is null ? KnownDevices.UserAgentOf(httpContext) : session.UserAgent,
#if (Saas)
            OrganisationId = organisation,
#endif
        }, cancellationToken);

        // After the new one is stored, so the session never looks ended to a refresh at the same
        // moment (RefreshEndpoint's grace period).
        if (replacing is not null)
        {
            await refreshTokenStore.RevokeAsync(replacing, refreshTokenHash, cancellationToken);
        }

        if (session is null)
        {
            SecurityEvents.SignedIn(logger, user.Id, sessionId, httpContext?.Request.Path.Value ?? "");
        }

        // A browser: the refresh token goes in its HttpOnly cookie, out of reach of page scripts.
        if (RefreshTokenCookie.IsRequested(httpContext))
        {
            RefreshTokenCookie.Write(httpContext!, refreshTokenPlaintext, refreshTokenExpiresAtUtc);
            return new LoginResponse(accessToken, RefreshToken: null, expiresAtUtc);
        }

        return new LoginResponse(accessToken, refreshTokenPlaintext, expiresAtUtc);
    }
}
