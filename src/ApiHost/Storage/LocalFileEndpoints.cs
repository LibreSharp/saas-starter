using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;

namespace ApiHost.Storage;

// The signed URLs of LocalFileStorage: PUT /api/files?token=... uploads, GET downloads. The token
// is the only permission needed, as with S3 and Azure signed URLs. With another provider these
// answer 404.
public static class LocalFileEndpoints
{
    // Pictures the browser can show safely. Every other type (HTML, SVG, PDF, ...) downloads as an
    // attachment: files come from the app's own origin here, so a page or SVG opened in the browser
    // could otherwise run scripts as the app.
    private static readonly HashSet<string> InlineTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/png", "image/jpeg", "image/gif", "image/webp", "image/avif",
    };

    public static void MapLocalFiles(this IEndpointRouteBuilder app)
    {
        app.MapPut(LocalFileStorage.Path, UploadAsync).AllowAnonymous().ExcludeFromDescription();
        app.MapGet(LocalFileStorage.Path, DownloadAsync).AllowAnonymous().ExcludeFromDescription();
    }

    private static async Task<IResult> UploadAsync(HttpContext context, string? token, IOptions<StorageOptions> options, IServiceProvider services, CancellationToken cancellationToken)
    {
        if (options.Value.Provider != StorageProvider.Local)
        {
            return Results.NotFound();
        }

        var local = services.GetRequiredService<LocalFileStorage>();

        var signed = local.ReadToken(token);
        if (signed is not { Operation: LocalFileStorage.Operation.Upload })
        {
            return Results.Problem("The upload link is invalid or has expired.", statusCode: StatusCodes.Status403Forbidden);
        }

        // The same rule as an S3 signed upload: the Content-Type is part of what was signed.
        if (!string.Equals(context.Request.ContentType, signed.ContentType, StringComparison.OrdinalIgnoreCase))
        {
            return Results.Problem($"Upload this file with Content-Type: {signed.ContentType}.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (context.Request.ContentLength > local.MaxUploadBytes)
        {
            return Results.Problem("The file is too large.", statusCode: StatusCodes.Status413PayloadTooLarge);
        }

        // Also stops uploads that don't say their length up front.
        if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
        {
            limit.MaxRequestBodySize = local.MaxUploadBytes;
        }

        try
        {
            await local.SaveAsync(signed.Key, context.Request.Body, signed.ContentType, cancellationToken);
        }
        catch (BadHttpRequestException exception) when (exception.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return Results.Problem("The file is too large.", statusCode: StatusCodes.Status413PayloadTooLarge);
        }

        return Results.Ok();
    }

    private static async Task<IResult> DownloadAsync(HttpContext context, string? token, IOptions<StorageOptions> options, IServiceProvider services, CancellationToken cancellationToken)
    {
        if (options.Value.Provider != StorageProvider.Local)
        {
            return Results.NotFound();
        }

        var local = services.GetRequiredService<LocalFileStorage>();

        var signed = local.ReadToken(token);
        if (signed is not { Operation: LocalFileStorage.Operation.Download })
        {
            return Results.Problem("The download link is invalid or has expired.", statusCode: StatusCodes.Status403Forbidden);
        }

        var stream = await local.OpenReadAsync(signed.Key, cancellationToken);
        if (stream is null)
        {
            return Results.NotFound();
        }

        // Nothing in a stored file may run: no scripts, no plugins, no forms, even if it's opened
        // directly rather than shown in an <img>.
        context.Response.Headers.ContentSecurityPolicy = "default-src 'none'; sandbox";
        context.Response.Headers.CacheControl = "private, max-age=300";

        var contentType = LocalFileStorage.ContentTypeOf(signed.Key);
        var inline = InlineTypes.Contains(contentType);
        return Results.File(stream, contentType, fileDownloadName: inline ? null : System.IO.Path.GetFileName(signed.Key), enableRangeProcessing: true);
    }
}
