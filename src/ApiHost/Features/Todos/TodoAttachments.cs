using ApiHost.Localization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluentValidation;
using JasperFx.Core;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.DataProtection;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace ApiHost.Features.Todos;

// Files attached to a Todo: the example of large uploads that go straight from the browser to
// file storage with signed URLs (see Storage/IFileStorage.cs and docs/file-storage.md), so the
// app never holds a file in memory. The endpoints are in TodoAttachmentEndpoints:
//
//   1. POST /api/todos/{id}/attachments/uploads  (the file's name, type and size)
//      Checks the Todo has room and the file isn't too large, and returns a signed upload URL
//      and an upload token: the file's key, name and type, encrypted so the browser can't change
//      them, and only valid until the URL expires.
//   2. The browser PUTs the file to the URL.
//   3. POST /api/todos/{id}/attachments  (the upload token)
//      Checks the file arrived and isn't over the limit (S3 and Azure can't limit a signed
//      upload's size), then adds it to the Todo.
//
// GET /api/todos/{id}/attachments/{attachmentId} returns a short-lived download URL, and DELETE
// removes the attachment. Files go with their owner (the user, or the organisation) through
// DeleteStoredFiles, as pictures do.
public class AttachmentOptions
{
    public const string SectionName = "Attachments";

    // The largest file that may be attached. With Storage:Provider Local, Storage:Local:
    // MaxUploadBytes must be at least this too.
    public long MaxBytes { get; set; } = 25 * 1024 * 1024;

    // How many files one Todo may have.
    public int MaxPerTodo { get; set; } = 10;
}

// Key: where the file is in storage. Not a secret (downloads need a signed URL), but it's the
// app's business, so the client never needs it.
public record TodoAttachment(Guid Id, string FileName, string ContentType, long Size, string Key, DateTimeOffset AddedAt);

public record StartAttachmentUpload(string FileName, string ContentType, long Size);

public class StartAttachmentUploadValidator : AbstractValidator<StartAttachmentUpload>
{
    public StartAttachmentUploadValidator()
    {
        RuleFor(x => x.FileName).NotEmpty().MaximumLength(TodoAttachmentFiles.MaxFileNameLength)
            .Must(name => !name.Any(char.IsControl)).WithMessage(_ => Texts.T("The file name can't contain control characters."));
        RuleFor(x => x.ContentType).NotEmpty().MaximumLength(TodoAttachmentFiles.MaxContentTypeLength)
            .Matches(TodoAttachmentFiles.ContentTypePattern()).WithMessage(_ => Texts.T("Use a content type such as application/pdf."));
        RuleFor(x => x.Size).GreaterThan(0);
    }
}

// Url may be relative to the app (local disk) or absolute (S3, Azure); the upload must send
// Headers. UploadToken goes back to POST /api/todos/{id}/attachments once the file is up.
public record AttachmentUploadStarted(string UploadUrl, IReadOnlyDictionary<string, string> Headers, DateTimeOffset ExpiresAt, string UploadToken);

public record FinishAttachmentUpload(string UploadToken);

public class FinishAttachmentUploadValidator : AbstractValidator<FinishAttachmentUpload>
{
    public FinishAttachmentUploadValidator() => RuleFor(x => x.UploadToken).NotEmpty();
}

public record AttachmentDownload(string Url);

// An upload that has been started but not finished: what the upload token holds.
public record PendingAttachment(Guid TodoId, Guid Id, string Key, string FileName, string ContentType);

public static partial class TodoAttachmentFiles
{
    public const int MaxFileNameLength = 255;
    public const int MaxContentTypeLength = 100;

    // How long the browser has to upload the file and finish, and to start a download.
    public static readonly TimeSpan UploadLifetime = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan DownloadLifetime = TimeSpan.FromMinutes(5);

    // When a started upload is checked, by when it has either been finished or never will be:
    // if it wasn't, its file (if any) is deleted, so abandoned uploads don't stay in storage.
    public static readonly TimeSpan RecheckAfter = UploadLifetime + TimeSpan.FromMinutes(10);

    [GeneratedRegex(@"^[A-Za-z0-9!#$&^_.+-]+/[A-Za-z0-9!#$&^_.+-]+$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    public static partial Regex ContentTypePattern();

    // A new upload into the Todo's folder, such as "users/{id}/todos/{todoId}/{attachmentId}.pdf".
    // The file name's extension is kept when it's plain (local disk takes the content type from
    // it); the name itself is only kept in the Todo, so any name works.
    public static PendingAttachment NewUpload(string folder, Guid todoId, StartAttachmentUpload request)
    {
        var id = Guid.CreateVersion7();
        var extension = Path.GetExtension(request.FileName).ToLowerInvariant();
        if (!PlainExtension().IsMatch(extension))
        {
            extension = string.Empty;
        }

        return new PendingAttachment(todoId, id, $"{folder}/{id:N}{extension}", request.FileName.Trim(), request.ContentType);
    }

    // Where the browser uploads to. Finishing moves the file to the attachment's own key, which the
    // signed upload URL doesn't reach, so what was checked can't be replaced.
    public static string UploadKeyOf(string key)
        => key.Insert(key.LastIndexOf('/') + 1, "uploads/");

    // Why the Todo can't take a file of this size, or null if it can.
    public static string? Refusal(int attachments, long size, AttachmentOptions options)
        => attachments >= options.MaxPerTodo ? Texts.T("A todo can have at most {0} attachments.", options.MaxPerTodo)
            : size > options.MaxBytes ? Texts.T("The file can be at most {0} MB.", options.MaxBytes / (1024 * 1024))
            : null;

    // 400 with the reason, as the other endpoints' validation errors are (the client shows it).
    public static ValidationProblem Refused(string message)
        => TypedResults.ValidationProblem(new Dictionary<string, string[]>(StringComparer.Ordinal) { ["File"] = [Texts.T(message)] });

    [GeneratedRegex(@"^\.[a-z0-9]{1,10}$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex PlainExtension();
}

// Encrypts upload tokens with ASP.NET Core Data Protection, so the browser can carry an upload's
// details between the two requests without being able to change them.
public sealed class AttachmentUploadTokens(IDataProtectionProvider dataProtection)
{
    private readonly ITimeLimitedDataProtector _protector =
        dataProtection.CreateProtector("ApiHost.Todos.AttachmentUploads").ToTimeLimitedDataProtector();

    public string Protect(PendingAttachment pending, DateTimeOffset expiresAt)
        => _protector.Protect(JsonSerializer.Serialize(pending), expiresAt);

    // The upload, or null if the token isn't genuine or has expired.
    public PendingAttachment? Unprotect(string token)
    {
        try
        {
            return JsonSerializer.Deserialize<PendingAttachment>(_protector.Unprotect(token));
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException)
        {
            return null;
        }
    }
}

// Deletes an attachment's file unless the Todo still has it: sent when an upload starts (checked
// once it can no longer be finished) and when an attachment is removed. Through the durable
// outbox, so only once the change is saved, and retried until storage answers.
public record DeleteAttachmentIfUnused(Guid TodoId, Guid AttachmentId, string Key);

public static class AttachmentCleanup
{
    public static void Configure(HandlerChain chain)
        => chain.OnAnyException().ScheduleRetry(1.Minutes(), 10.Minutes(), 1.Hours());
}
