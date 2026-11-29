using ApiHost.Identity;
using ApiHost.Pictures;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Wolverine.Http;

namespace ApiHost.Features.Account;

// PictureUrl: the uploaded profile picture, or null (the client then shows the Gravatar or initials).
// HasPassword and TwoFactorEnabled: what Settings asks for before changing the email or deleting
// the account (TwoFactor.ConfirmItsYouAsync).
public record MeResponse(
    string UserId, string Email, string? DisplayName, IReadOnlyList<string> Roles, string? PictureUrl, bool HasPassword, bool TwoFactorEnabled)
{
    public static async Task<MeResponse> FromAsync(ApplicationUser user, UserManager<ApplicationUser> userManager)
        => new(user.Id, user.Email ?? string.Empty, user.DisplayName, [.. await userManager.GetRolesAsync(user)], PictureFiles.Url(user.PictureKey),
            await userManager.HasPasswordAsync(user), await userManager.GetTwoFactorEnabledAsync(user));
}

public static class MeEndpoint
{
    // Read from the database rather than the token's claims, so a changed email, display name or
    // role shows straight away.
    [Authorize]
    [WolverineGet("/api/auth/me")]
    public static async Task<Results<Ok<MeResponse>, UnauthorizedHttpResult>> Get(
        ClaimsPrincipal principal, UserManager<ApplicationUser> userManager)
    {
        var user = await userManager.FindByIdAsync(principal.GetUserId());
        return user is null ? TypedResults.Unauthorized() : TypedResults.Ok(await MeResponse.FromAsync(user, userManager));
    }
}
