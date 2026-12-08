using ApiHost.Localization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;

namespace ApiHost.Storage;

// The signed URLs of LocalFileStorage: PUT /api/files?token=... uploads, GET downloads. The token
// is the only permission needed, as with S3 and Azure signed URLs. With another provider these
// answer 404.
public static class LocalFileEndpoints
{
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
            return Results.Problem(Texts.T("The upload link is invalid or has expired."), statusCode: StatusCodes.Status403Forbidden);
        }

        // The same rule as an S3 signed upload: the Content-Type is part of what was signed.
        if (!string.Equals(context.Request.ContentType, signed.Detail, StringComparison.OrdinalIgnoreCase))
        {
            return Results.Problem(Texts.T("Upload this file with Content-Type: {0}.", signed.Detail), statusCode: StatusCodes.Status400BadRequest);
        }

        if (context.Request.ContentLength > local.MaxUploadBytes)
        {
            return Results.Problem(Texts.T("The file is too large."), statusCode: StatusCodes.Status413PayloadTooLarge);
        }

        // Also stops uploads that don't say their length up front.
        if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
        {
            limit.MaxRequestBodySize = local.MaxUploadBytes;
        }

        try
        {
            await local.SaveAsync(signed.Key, context.Request.Body, signed.Detail, cancellationToken);
        }
        catch (BadHttpRequestException exception) when (exception.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return Results.Problem(Texts.T("The file is too large."), statusCode: StatusCodes.Status413PayloadTooLarge);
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
            return Results.Problem(Texts.T("The download link is invalid or has expired."), statusCode: StatusCodes.Status403Forbidden);
        }

        var stream = await local.OpenReadAsync(signed.Key, cancellationToken);
        if (stream is null)
        {
            return Results.NotFound();
        }

        // Files come from the app's own address here, so a page or SVG opened in the browser could
        // otherwise run scripts as the app. It downloads as an attachment (as with S3 and Azure),
        // and nothing in it may run even if it's opened anyway: no scripts, plugins or forms.
        context.Response.Headers.ContentSecurityPolicy = "default-src 'none'; sandbox";
        context.Response.Headers.CacheControl = "private, max-age=300";
        context.Response.Headers.ContentDisposition = FileDownloads.AttachmentHeader(signed.Detail);
        return Results.File(stream, LocalFileStorage.ContentTypeOf(signed.Key), enableRangeProcessing: true);
    }
}
