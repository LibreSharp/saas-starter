using ApiHost.Localization;
using ApiHost.Identity;
#if (Saas)
using ApiHost.Organisations;
#endif
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Wolverine;
using Microsoft.AspNetCore.RateLimiting;
using Wolverine.Http;

namespace ApiHost.Features.Account;

// Password: needed when the account has one. TwoFactorCode: needed when two-factor
// authentication is on (TwoFactor.ConfirmItsYouAsync).
public record DeleteAccountRequest(string? Password, string? TwoFactorCode = null);

public static class DeleteAccountEndpoint
{
    // Permanently deletes the account. The password (and a code, with two-factor on) is required
    // again, so a stolen access token alone can't delete it. The user's data in other features is deleted by their
    // AccountDeleted handlers.
    [Authorize]
    [EnableRateLimiting(AuthRateLimiting.Policy)]
    [WolverinePost("/api/account/delete")]
    public static async Task<(Results<NoContent, ValidationProblem, UnauthorizedHttpResult>, OutgoingMessages)> Post(
        DeleteAccountRequest request,
        ClaimsPrincipal principal,
        UserManager<ApplicationUser> userManager,
        IRefreshTokenStore refreshTokenStore,
#if (Saas)
        OrganisationAccess organisations,
#endif
        CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(principal.GetUserId());
        if (user is null)
        {
            return (TypedResults.Unauthorized(), []);
        }

        if (await userManager.ConfirmItsYouAsync(user, request.Password, request.TwoFactorCode, nameof(DeleteAccountRequest.Password)) is { } notConfirmed)
        {
            return (notConfirmed, []);
        }

#if (Saas)
        // Every organisation keeps an owner.
        var needingOwner = await organisations.NeedingAnotherOwnerAsync(user.Id, cancellationToken);
        if (needingOwner.Count > 0)
        {
            return (IdentityResultExtensions.ValidationProblem("Password",
                Texts.T("Make someone else an owner of {0} first.", string.Join(", ", needingOwner))), []);
        }

#endif
        await refreshTokenStore.RevokeAllForUserAsync(user.Id, cancellationToken);
        var result = await userManager.DeleteAsync(user);
        if (!result.Succeeded)
        {
            return (result.ToValidationProblem(), []);
        }

        return (TypedResults.NoContent(), [new AccountDeleted(user.Id)]);
    }
}
