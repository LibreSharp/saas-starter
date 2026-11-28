using System.Security.Claims;
using ApiHost.Identity;
using ApiHost.Organisations;
using ApiHost.Pictures;
using ApiHost.Storage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Wolverine;
using Wolverine.Http;

namespace ApiHost.Features.Organisations;

// The current organisation's logo, which owners and admins set and remove. The body is the picture
// itself, as for profile pictures (Features/Account/PictureEndpoints.cs). Without one, the client
// shows the organisation's initials.
public static class OrganisationLogoEndpoints
{
    [Authorize]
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
        await storage.SaveAsync(key, new MemoryStream(bytes!), image!.ContentType, cancellationToken);
        return await ReplaceAsync(organisation, membership, key, store, cancellationToken);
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

        return OrganisationRoles.CanManageMembers(membership.Role)
            ? await ReplaceAsync(organisation, membership, null, store, cancellationToken)
            : (TypedResults.Forbid(), []);
    }

    private static async Task<(Organisation?, Membership?)> FindAsync(ClaimsPrincipal user, IOrganisationStore store, CancellationToken cancellationToken)
    {
        var organisationId = user.GetOrganisationId();
        return (await store.FindAsync(organisationId, cancellationToken), await store.FindMembershipAsync(organisationId, user.GetUserId(), cancellationToken));
    }

    // Points the organisation at the new logo (or none), then deletes the old one in the background.
    private static async Task<(Results<Ok<CurrentOrganisation>, ValidationProblem, NotFound, ForbidHttpResult>, OutgoingMessages)> ReplaceAsync(
        Organisation organisation, Membership membership, string? key, IOrganisationStore store, CancellationToken cancellationToken)
    {
        var previous = organisation.LogoKey;
        organisation.LogoKey = key;
        await store.SaveAsync(organisation, cancellationToken);

        var messages = new OutgoingMessages();
        if (previous is not null)
        {
            messages.Add(new DeleteStoredFile(previous));
        }

        return (TypedResults.Ok(new CurrentOrganisation(organisation.Id, organisation.Name, membership.Role, PictureFiles.Url(key))), messages);
    }
}

// A deleted organisation's files (its logo, and anything else kept under organisations/{id}/) go
// with it. No retry policy here: Wolverine runs every OrganisationDeleted handler as one chain, so
// a policy on one would change how all of them retry.
public static class DeleteFilesOfDeletedOrganisationHandler
{
    public static Task Handle(OrganisationDeleted message, IFileStorage storage, CancellationToken cancellationToken)
        => storage.DeleteAllAsync($"{PictureFiles.OrganisationFolder(message.OrganisationId)}/", cancellationToken);
}
