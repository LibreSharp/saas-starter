using ApiHost.Identity;
using ApiHost.Storage;
using JasperFx.Core;
using Microsoft.AspNetCore.Identity;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;
#if (Saas)
using ApiHost.Organisations;
#endif

namespace ApiHost.Pictures;

// Deletes a stored picture unless its owner (the user, or the organisation, named by the key)
// still uses it. Checking rather than deleting outright keeps every outcome consistent:
//
// - After a new picture is saved, the previous one is checked straight away and deleted, unless
//   the owner is using it again by then.
// - The new picture is checked again later (PictureFiles.RecheckAfter). If a concurrent request
//   won (another upload, or one that loaded the user before this upload and saved after it), the
//   new picture is no longer used, and it's deleted instead of being left in storage forever.
//
// Sent through the durable outbox, so it happens only once the change is saved, and retried.
public record DeletePictureIfUnused(string Key);

public static class DeletePictureIfUnusedHandler
{
    public static void Configure(HandlerChain chain)
        => chain.OnAnyException().ScheduleRetry(1.Minutes(), 10.Minutes(), 1.Hours());

    public static async Task Handle(
        DeletePictureIfUnused message,
        UserManager<ApplicationUser> users,
#if (Saas)
        IOrganisationStore organisations,
#endif
        IFileStorage storage,
        CancellationToken cancellationToken)
    {
        var segments = message.Key.Split('/');
        if (segments.Length != 3)
        {
            return; // not a picture key: leave it alone
        }

        var inUse = segments[0] switch
        {
            "users" => (await users.FindByIdAsync(segments[1]))?.PictureKey == message.Key,
#if (Saas)
            "organisations" when Guid.TryParse(segments[1], out var organisationId)
                => (await organisations.FindAsync(organisationId, cancellationToken))?.LogoKey == message.Key,
#endif
            _ => true, // an owner this handler doesn't know: never delete
        };

        if (!inUse)
        {
            await storage.DeleteAsync(message.Key, cancellationToken);
        }
    }
}

// A deleted account's files (its picture, and anything else kept under users/{id}/) go with it,
// through DeleteStoredFiles: see there for why it's a message of its own. Published rather than
// returned: see DeleteStoredFiles.
public static class DeleteFilesOfDeletedAccountHandler
{
    public static ValueTask Handle(AccountDeleted message, IMessageContext context)
        => context.PublishAsync(new DeleteStoredFiles($"{PictureFiles.UserFolder(message.UserId)}/"));
}
