using System.Security.Cryptography;
using System.Text.RegularExpressions;
using ApiHost.Identity;
using ApiHost.Storage;
using JasperFx.Core;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace ApiHost.Pictures;

public class PictureOptions
{
    public const string SectionName = "Pictures";

    // Show a user's Gravatar (https://gravatar.com) when they haven't uploaded a picture. The
    // browser asks Gravatar for it with a SHA-256 hash of the user's email, which tells Gravatar
    // the hash and the viewer's IP address; false turns that off (initials are shown instead).
    public bool Gravatar { get; set; } = true;
}

// Profile pictures and organisation logos. The browser crops and resizes them to small squares
// before uploading them through the app (they're small, so no signed URL is needed); the app
// checks what arrives is a real picture (ImageFiles), keeps it with IFileStorage under a new
// random key each time, and serves it at /api/pictures/{key}. A new key for every upload means
// the URL never changes meaning, so browsers and CDNs can cache it for a year.
public static partial class PictureFiles
{
    public const int MaxBytes = 512 * 1024;
    public const int MaxSide = 1024;
    public const string Path = "/api/pictures";

    public static readonly string GravatarOrigin = "https://gravatar.com";

    // A new key for an owner's picture, such as "users/{id}/picture-{random}.webp".
    public static string NewKey(string owner, string name, ImageInfo image)
        => $"{owner}/{name}-{Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16))}.{image.Extension}";

    public static string UserFolder(string userId) => $"users/{userId}";

    public static string OrganisationFolder(Guid organisationId) => $"organisations/{organisationId}";

    public static string? Url(string? key) => key is null ? null : $"{Path}/{key}";

    // Reads an uploaded picture from the request body: at most MaxBytes, a PNG, JPEG or WebP,
    // and no side over MaxSide pixels. Returns the bytes and what they are, or why they were
    // refused.
    public static async Task<(byte[]? Bytes, ImageInfo? Image, string? Error)> ReadUploadAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        if (request.ContentLength > MaxBytes)
        {
            return (null, null, TooLarge);
        }

        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await request.Body.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaxBytes)
            {
                return (null, null, TooLarge);
            }

            buffer.Write(chunk, 0, read);
        }

        var bytes = buffer.ToArray();
        var image = ImageFiles.Read(bytes);
        if (image is null)
        {
            return (null, null, "Upload a PNG, JPEG or WebP picture.");
        }

        if (image.Width > MaxSide || image.Height > MaxSide)
        {
            return (null, null, $"The picture can be at most {MaxSide} × {MaxSide} pixels.");
        }

        return (bytes, image, null);
    }

    private static readonly string TooLarge = $"The picture can be at most {MaxBytes / 1024} KB.";

    // The pictures the endpoint serves: nothing else in storage is reachable through it.
    [GeneratedRegex("^(users|organisations)/[A-Za-z0-9-]+/(picture|logo)-[0-9a-f]{32}\\.(png|jpg|webp)$", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex PictureKey();

    // GET /api/pictures/{key}: anyone with the URL may see the picture (as with most apps'
    // avatars), and the key's random part makes it unguessable.
    public static void MapPictures(this IEndpointRouteBuilder app)
        => app.MapGet($"{Path}/{{**key}}", async (string key, HttpContext context, IFileStorage storage, CancellationToken cancellationToken) =>
            {
                if (!PictureKey().IsMatch(key))
                {
                    return Results.NotFound();
                }

                var stream = await storage.OpenReadAsync(key, cancellationToken);
                if (stream is null)
                {
                    return Results.NotFound();
                }

                context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
                context.Response.Headers.ContentSecurityPolicy = "default-src 'none'; sandbox";
                var contentType = key.EndsWith(".png", StringComparison.Ordinal) ? "image/png"
                    : key.EndsWith(".jpg", StringComparison.Ordinal) ? "image/jpeg"
                    : "image/webp";
                return Results.Stream(stream, contentType);
            })
            .AllowAnonymous()
            .ExcludeFromDescription();
}

// Deletes a stored file once the change that replaced it is saved (a new picture, a removed one).
// Sent through the durable outbox, so it happens only if that change commits, and is retried.
public record DeleteStoredFile(string Key);

public static class DeleteStoredFileHandler
{
    public static void Configure(HandlerChain chain)
        => chain.OnAnyException().ScheduleRetry(1.Minutes(), 10.Minutes(), 1.Hours());

    public static Task Handle(DeleteStoredFile message, IFileStorage storage, CancellationToken cancellationToken)
        => storage.DeleteAsync(message.Key, cancellationToken);
}

// A deleted account's files (its picture, and anything else kept under users/{id}/) go with it.
// No retry policy here: Wolverine runs every AccountDeleted handler as one chain, so a policy on
// one would change how all of them retry.
public static class DeleteFilesOfDeletedAccountHandler
{
    public static Task Handle(AccountDeleted message, IFileStorage storage, CancellationToken cancellationToken)
        => storage.DeleteAllAsync($"{PictureFiles.UserFolder(message.UserId)}/", cancellationToken);
}
