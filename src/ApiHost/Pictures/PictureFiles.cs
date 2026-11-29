using System.Security.Cryptography;
using System.Text.RegularExpressions;
using ApiHost.Storage;
using Wolverine;

namespace ApiHost.Pictures;

public class PictureOptions
{
    public const string SectionName = "Pictures";

    // Show a user's Gravatar (https://gravatar.com) when they haven't uploaded a picture. Off by
    // default: the browser would ask Gravatar for it with a SHA-256 hash of the user's email, which
    // tells a third party the hash and the viewer's IP address, so turn it on only if your privacy
    // policy says so. Without it, the user's initials are shown.
    public bool Gravatar { get; set; }

    // Picture, logo and Todo attachment uploads allowed per user per minute; more get 429 Too
    // Many Requests.
    public int UploadsPerMinute { get; set; } = 10;
}

// Profile pictures and organisation logos. The browser crops and resizes them to small squares
// before uploading them through the app (they're small, so no signed URL is needed); the app
// checks what arrives is a real picture (ImageFiles), keeps it with IFileStorage under a new
// random key each time, and serves it at /media/{key}. A new key for every upload means the URL
// never changes meaning, so browsers and CDNs can cache it for a year. It's outside /api/ so a CDN
// can cache it (see docs/how-to/put-cloudflare-in-front.md), and so the refresh token's cookie
// (Path=/api) isn't sent with it.
public static partial class PictureFiles
{
    public const int MaxBytes = 512 * 1024;
    public const int MaxSide = 1024;
    public const string Path = "/media";

    public static readonly string GravatarOrigin = "https://gravatar.com";

    // A new key for an owner's picture, such as "users/{id}/picture-{random}.webp".
    public static string NewKey(string owner, string name, ImageInfo image)
        => $"{owner}/{name}-{Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16))}.{image.Extension}";

    public static string UserFolder(string userId) => $"users/{userId}";

    public static string OrganisationFolder(Guid organisationId) => $"organisations/{organisationId}";

    public static string? Url(string? key) => key is null ? null : $"{Path}/{key}";

    // How long after an upload the new picture is checked again (DeletePictureIfUnused), by when
    // any change racing it has been saved.
    public static readonly TimeSpan RecheckAfter = TimeSpan.FromMinutes(10);

    // Messages to send once an owner's picture changed from previous to current: check the old
    // one now and the new one later, so whichever isn't in use is deleted (see PictureCleanup.cs).
    public static OutgoingMessages CleanUpAfterChange(string? previous, string? current)
    {
        var messages = new OutgoingMessages();
        if (previous is not null && previous != current)
        {
            messages.Add(new DeletePictureIfUnused(previous));
        }

        if (current is not null)
        {
            messages.Delay(new DeletePictureIfUnused(current), RecheckAfter);
        }

        return messages;
    }

    // Saves a checked picture, then points its owner at it with use, which returns whether that
    // was saved. If it wasn't (a validation error, a concurrency conflict) or it threw, the new file
    // is deleted again, so it isn't left in storage with nothing pointing at it.
    public static async Task<(TResult Result, OutgoingMessages Messages, bool Saved)> SaveAndUseAsync<TResult>(
        IFileStorage storage,
        string key,
        byte[] bytes,
        ImageInfo image,
        Func<Task<(TResult Result, OutgoingMessages Messages, bool Saved)>> use,
        CancellationToken cancellationToken)
    {
        await storage.SaveAsync(key, new MemoryStream(bytes), image.ContentType, cancellationToken);
        try
        {
            var outcome = await use();
            if (!outcome.Saved)
            {
                await storage.DeleteAsync(key, CancellationToken.None);
            }

            return outcome;
        }
        catch
        {
            await storage.DeleteAsync(key, CancellationToken.None);
            throw;
        }
    }

    // Uploads per user per minute (Pictures:UploadsPerMinute), for the endpoints marked
    // [EnableRateLimiting(UploadRateLimitPolicy)]: each one writes a file (pictures, logos, and Todo
    // attachments), so a script mustn't be able to write them as fast as it can.
    public const string UploadRateLimitPolicy = "picture-uploads";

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

    // GET /media/{key}: anyone with the URL may see the picture (as with most apps'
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
