using System.Security.Claims;
using ApiHost.Identity;
using ApiHost.Pictures;
using ApiHost.Storage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Wolverine;
using Wolverine.Http;

namespace ApiHost.Features.Account;

// The signed-in user's profile picture. The body is the picture itself (PNG, JPEG or WebP, at most
// 512 KB and 1024 pixels a side), which the browser has already cropped and resized. Without one,
// the client shows the user's Gravatar if Pictures:Gravatar is on, then their initials.
public static class PictureEndpoints
{
    [Authorize]
    [EnableRateLimiting(PictureFiles.UploadRateLimitPolicy)]
    [WolverinePut("/api/account/picture")]
    public static async Task<(Results<Ok<MeResponse>, ValidationProblem, UnauthorizedHttpResult>, OutgoingMessages)> Put(
        HttpRequest request, ClaimsPrincipal principal, UserManager<ApplicationUser> userManager, IFileStorage storage, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(principal.GetUserId());
        if (user is null)
        {
            return (TypedResults.Unauthorized(), []);
        }

        var (bytes, image, error) = await PictureFiles.ReadUploadAsync(request, cancellationToken);
        if (error is not null)
        {
            return (IdentityResultExtensions.ValidationProblem("Picture", error), []);
        }

        var key = PictureFiles.NewKey(PictureFiles.UserFolder(user.Id), "picture", image!);
        var (response, messages, _) = await PictureFiles.SaveAndUseAsync(
            storage, key, bytes!, image!, () => ReplaceAsync(user, key, userManager), cancellationToken);
        return (response, messages);
    }

    [Authorize]
    [WolverineDelete("/api/account/picture")]
    public static async Task<(Results<Ok<MeResponse>, ValidationProblem, UnauthorizedHttpResult>, OutgoingMessages)> Delete(
        ClaimsPrincipal principal, UserManager<ApplicationUser> userManager)
    {
        var user = await userManager.FindByIdAsync(principal.GetUserId());
        if (user is null)
        {
            return (TypedResults.Unauthorized(), []);
        }

        var (response, messages, _) = await ReplaceAsync(user, null, userManager);
        return (response, messages);
    }

    // Points the user at the new picture (or none). The old one is deleted in the background, and
    // the new one checked again later (PictureFiles.CleanUpAfterChange).
    private static async Task<(Results<Ok<MeResponse>, ValidationProblem, UnauthorizedHttpResult>, OutgoingMessages, bool Saved)> ReplaceAsync(
        ApplicationUser user, string? key, UserManager<ApplicationUser> userManager)
    {
        var previous = user.PictureKey;
        user.PictureKey = key;
        var result = await userManager.UpdateAsync(user);
        return result.Succeeded
            ? (TypedResults.Ok(await MeResponse.FromAsync(user, userManager)), PictureFiles.CleanUpAfterChange(previous, key), true)
            : (result.ToValidationProblem(), [], false);
    }
}
