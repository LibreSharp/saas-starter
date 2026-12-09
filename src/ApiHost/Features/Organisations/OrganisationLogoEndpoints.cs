using System.Security.Claims;
using ApiHost.Identity;
using ApiHost.Organisations;
using ApiHost.Pictures;
using ApiHost.Storage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.RateLimiting;
using Wolverine;
using Wolverine.Http;

namespace ApiHost.Features.Organisations;

// The current organisation's logo, which owners and admins set and remove. The body is the picture
// itself, as for profile pictures (Features/Account/PictureEndpoints.cs). Without one, the client
// shows the organisation's initials.
public static class OrganisationLogoEndpoints
{
    [Authorize]
    [EnableRateLimiting(PictureFiles.UploadRateLimitPolicy)]
    [WolverinePut("/api/organisation/logo")]
    public static async Task<(Results<Ok<CurrentOrganisation>, ValidationProblem, NotFound, ForbidHttpResult>, OutgoingMessages)> Put(
        HttpRequest request, ClaimsPrincipal user, IOrganisationStore store, IFileStorage storage, CancellationToken cancellationToken)
    {
        var (organisation, membership) = await FindAsync(user, store, cancellationToken);
        if (organisation is null || membership is null)
        {
            return (TypedResults.NotFound(), []);
        }

        if (!OrganisationRoles.CanManageMembers(membership.Role))
        {
            return (TypedResults.Forbid(), []);
        }

        var (bytes, image, error) = await PictureFiles.ReadUploadAsync(request, cancellationToken);
        if (error is not null)
        {
            return (IdentityResultExtensions.ValidationProblem("Logo", error), []);
        }

        var key = PictureFiles.NewKey(PictureFiles.OrganisationFolder(organisation.Id), "logo", image!);
        var (response, messages, _) = await PictureFiles.SaveAndUseAsync(
            storage, key, bytes!, image!, () => ReplaceAsync(organisation, membership, key, store, cancellationToken), cancellationToken);
        return (response, messages);
    }

    [Authorize]
    [WolverineDelete("/api/organisation/logo")]
    public static async Task<(Results<Ok<CurrentOrganisation>, ValidationProblem, NotFound, ForbidHttpResult>, OutgoingMessages)> Delete(
        ClaimsPrincipal user, IOrganisationStore store, CancellationToken cancellationToken)
    {
        var (organisation, membership) = await FindAsync(user, store, cancellationToken);
        if (organisation is null || membership is null)
        {
            return (TypedResults.NotFound(), []);
        }

        if (!OrganisationRoles.CanManageMembers(membership.Role))
        {
            return (TypedResults.Forbid(), []);
        }

        var (response, messages, _) = await ReplaceAsync(organisation, membership, null, store, cancellationToken);
        return (response, messages);
    }

    private static async Task<(Organisation?, Membership?)> FindAsync(ClaimsPrincipal user, IOrganisationStore store, CancellationToken cancellationToken)
    {
        var organisationId = user.GetOrganisationId();
        return (await store.FindAsync(organisationId, cancellationToken), await store.FindMembershipAsync(organisationId, user.GetUserId(), cancellationToken));
    }

    // Points the organisation at the new logo (or none). The old one is deleted in the background,
    // and the new one checked again later (PictureFiles.CleanUpAfterChange). Saving throws if it
    // fails, so it's always saved when this returns.
    private static async Task<(Results<Ok<CurrentOrganisation>, ValidationProblem, NotFound, ForbidHttpResult>, OutgoingMessages, bool Saved)> ReplaceAsync(
        Organisation organisation, Membership membership, string? key, IOrganisationStore store, CancellationToken cancellationToken)
    {
        var previous = organisation.LogoKey;
        organisation.LogoKey = key;
        await store.SaveAsync(organisation, cancellationToken);
        return (TypedResults.Ok(new CurrentOrganisation(organisation.Id, organisation.Name, membership.Role, PictureFiles.Url(key), organisation.RequireTwoFactor, !organisation.BlockAiAssistants)),
            PictureFiles.CleanUpAfterChange(previous, key), true);
    }
}

// A deleted organisation's files (its logo, and anything else kept under organisations/{id}/) go
// with it, through DeleteStoredFiles: see there for why it's a message of its own. Published
// rather than returned: see DeleteStoredFiles.
public static class DeleteFilesOfDeletedOrganisationHandler
{
    public static ValueTask Handle(OrganisationDeleted message, IMessageContext context)
        => context.PublishAsync(new DeleteStoredFiles($"{PictureFiles.OrganisationFolder(message.OrganisationId)}/"));
}
