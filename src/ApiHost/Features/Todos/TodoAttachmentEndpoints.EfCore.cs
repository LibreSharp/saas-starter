using System.Security.Claims;
#if (Saas)
using ApiHost.Organisations;
#endif
#if (Identity)
using ApiHost.Identity;
using ApiHost.Pictures;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
#endif
using ApiHost.Data.EfCore;
using ApiHost.Storage;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Wolverine;
using Wolverine.Http;
using Wolverine.Runtime.Handlers;

namespace ApiHost.Features.Todos;

// Attaching files to a Todo with signed URLs: see TodoAttachments.cs for the steps. Attachments
// are rows of their own (AppDbContext), so two uploads finishing at once both get added.
public static class TodoAttachmentEndpoints
{
    // Step 1: room for the file? Then a signed upload URL, and a token to finish with.
#if (Identity)
    [Authorize]
    [EnableRateLimiting(PictureFiles.UploadRateLimitPolicy)]
#endif
    [WolverinePost("/api/todos/{id}/attachments/uploads")]
    public static async Task<(Results<Ok<AttachmentUploadStarted>, NotFound, ValidationProblem>, OutgoingMessages)> StartUpload(
        Guid id,
        StartAttachmentUpload request,
        AppDbContext db,
        ClaimsPrincipal user,
        IFileStorage storage,
        AttachmentUploadTokens tokens,
        IOptions<AttachmentOptions> options,
        CancellationToken cancellationToken)
    {
        var todo = await FindAsync(db.Todos.AsNoTracking(), id, user, cancellationToken);
        if (todo is null)
        {
            return (TypedResults.NotFound(), []);
        }

        if (TodoAttachmentFiles.Refusal(todo.Attachments.Count, request.Size, options.Value) is { } refusal)
        {
            return (TodoAttachmentFiles.Refused(refusal), []);
        }

        var pending = TodoAttachmentFiles.NewUpload(Folder(todo, user), todo.Id, request);
        var upload = await storage.CreateUploadUrlAsync(pending.Key, pending.ContentType, TodoAttachmentFiles.UploadLifetime, cancellationToken);

        // If the upload is never finished, this deletes whatever was uploaded.
        var messages = new OutgoingMessages();
        messages.Delay(new DeleteAttachmentIfUnused(todo.Id, pending.Id, pending.Key), TodoAttachmentFiles.RecheckAfter);
        return (TypedResults.Ok(new AttachmentUploadStarted(upload.Url, upload.Headers, upload.ExpiresAt, tokens.Protect(pending, upload.ExpiresAt))), messages);
    }

    // Step 3: the file is up. Check it, then add it to the Todo.
#if (Identity)
    [Authorize]
#endif
    [WolverinePost("/api/todos/{id}/attachments")]
    public static async Task<(Results<Ok<TodoAttachment>, NotFound, ValidationProblem>, OutgoingMessages)> FinishUpload(
        Guid id,
        FinishAttachmentUpload request,
        AppDbContext db,
        ClaimsPrincipal user,
        IFileStorage storage,
        AttachmentUploadTokens tokens,
        IOptions<AttachmentOptions> options,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var pending = tokens.Unprotect(request.UploadToken);
        if (pending is null || pending.TodoId != id)
        {
            return (TodoAttachmentFiles.Refused("The upload has expired. Upload the file again."), []);
        }

        var todo = await FindAsync(db.Todos, id, user, cancellationToken);
        if (todo is null)
        {
            return (TypedResults.NotFound(), []);
        }

        // Finishing twice (a retry after a lost response) gives the same attachment.
        if (todo.Attachments.FirstOrDefault(a => a.Id == pending.Id) is { } existing)
        {
            return (TypedResults.Ok(existing), []);
        }

        var stored = await storage.GetInfoAsync(pending.Key, cancellationToken);
        if (stored is null)
        {
            return (TodoAttachmentFiles.Refused("The file hasn't been uploaded."), []);
        }

        if (TodoAttachmentFiles.Refusal(todo.Attachments.Count, stored.Size, options.Value) is { } refusal)
        {
            await storage.DeleteAsync(pending.Key, cancellationToken);
            return (TodoAttachmentFiles.Refused(refusal), []);
        }

        // Saved when the endpoint returns (AutoApplyTransactions), with the notification.
        var attachment = new TodoAttachment(pending.Id, pending.FileName, pending.ContentType, stored.Size, pending.Key, clock.GetUtcNow());
        todo.Attachments.Add(attachment);
        return (TypedResults.Ok(attachment), [Changed(todo, user)]);
    }

    // A short-lived URL the browser downloads the file from, saved under its name.
#if (Identity)
    [Authorize]
#endif
    [WolverineGet("/api/todos/{id}/attachments/{attachmentId}")]
    public static async Task<Results<Ok<AttachmentDownload>, NotFound>> Download(
        Guid id, Guid attachmentId, AppDbContext db, ClaimsPrincipal user, IFileStorage storage, CancellationToken cancellationToken)
    {
        var todo = await FindAsync(db.Todos.AsNoTracking(), id, user, cancellationToken);
        var attachment = todo?.Attachments.FirstOrDefault(a => a.Id == attachmentId);
        if (attachment is null)
        {
            return TypedResults.NotFound();
        }

        var url = await storage.CreateDownloadUrlAsync(attachment.Key, attachment.FileName, TodoAttachmentFiles.DownloadLifetime, cancellationToken);
        return TypedResults.Ok(new AttachmentDownload(url));
    }

    // Removes the attachment; its file is deleted once that's saved.
#if (Identity)
    [Authorize]
#endif
    [WolverineDelete("/api/todos/{id}/attachments/{attachmentId}")]
    public static async Task<(Results<NoContent, NotFound>, OutgoingMessages)> Remove(
        Guid id, Guid attachmentId, AppDbContext db, ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        var todo = await FindAsync(db.Todos, id, user, cancellationToken);
        var attachment = todo?.Attachments.FirstOrDefault(a => a.Id == attachmentId);
        if (attachment is null)
        {
            return (TypedResults.NotFound(), []);
        }

        todo!.Attachments.Remove(attachment);
        return (TypedResults.NoContent(), [new DeleteAttachmentIfUnused(id, attachmentId, attachment.Key), Changed(todo, user)]);
    }
#if (Saas)

    // The DbContext only sees the request's organisation, so another organisation's Todo isn't
    // found at all.
    private static Task<Todo?> FindAsync(IQueryable<Todo> todos, Guid id, ClaimsPrincipal user, CancellationToken cancellationToken)
        => todos.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    private static string Folder(Todo todo, ClaimsPrincipal user) => $"organisations/{user.GetOrganisationId()}/todos/{todo.Id}";

    private static object Changed(Todo todo, ClaimsPrincipal user) => TodoNotifications.Changed(todo.Id, user.GetOrganisationId().ToString());
#elif (Identity)

    // Another user's Todo is reported as missing, so ids can't be probed for existence.
    private static Task<Todo?> FindAsync(IQueryable<Todo> todos, Guid id, ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        var userId = user.GetUserId();
        return todos.FirstOrDefaultAsync(t => t.Id == id && t.OwnerId == userId, cancellationToken);
    }

    // Under users/{id}/, so the files go when the account is deleted.
    private static string Folder(Todo todo, ClaimsPrincipal user) => $"{PictureFiles.UserFolder(todo.OwnerId)}/todos/{todo.Id}";

    private static object Changed(Todo todo, ClaimsPrincipal user) => TodoNotifications.Changed(todo.Id, todo.OwnerId);
#else

    private static Task<Todo?> FindAsync(IQueryable<Todo> todos, Guid id, ClaimsPrincipal user, CancellationToken cancellationToken)
        => todos.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    private static string Folder(Todo todo, ClaimsPrincipal user) => $"todos/{todo.Id}";

    private static object Changed(Todo todo, ClaimsPrincipal user) => TodoNotifications.Changed(todo.Id);
#endif
}

public static class DeleteAttachmentIfUnusedHandler
{
    public static void Configure(HandlerChain chain) => AttachmentCleanup.Configure(chain);

    // With organisations, the message keeps the organisation it was sent in, and Wolverine opens
    // the DbContext for it.
    public static async Task Handle(DeleteAttachmentIfUnused message, AppDbContext db, IFileStorage storage, CancellationToken cancellationToken)
    {
        var inUse = await db.Todos.AsNoTracking()
            .AnyAsync(t => t.Id == message.TodoId && t.Attachments.Any(a => a.Id == message.AttachmentId), cancellationToken);
        if (!inUse)
        {
            await storage.DeleteAsync(message.Key, cancellationToken);
        }
    }
}
