namespace ApiHost.Storage;

// Where the app keeps files people upload (pictures, attachments, imports): local disk, any
// S3-compatible store, or Azure Blob Storage, chosen by Storage:Provider (see StorageSetup.cs and
// docs/file-storage.md). Features use only this interface, so they work the same with every
// provider.
//
// Browsers upload and download directly with short-lived signed URLs, so large files never pass
// through the app's memory:
//
//   1. The browser asks a feature's endpoint to upload. The endpoint picks the key and calls
//      CreateUploadUrlAsync.
//   2. The browser PUTs the file to that URL, with the returned headers.
//   3. The browser tells the endpoint it's done. The endpoint moves the file to a key of its own
//      (MoveAsync), as the signed URL works until it expires, then checks it with GetInfoAsync and
//      deletes it if it doesn't qualify: S3 and Azure can't limit a signed upload's size, so this
//      check is what enforces limits.
//
// Keys are paths such as "organisations/{id}/logo.webp": segments of letters, digits, '.', '_'
// and '-', separated by '/' (see FileKeys). Put the owner first (the organisation or user ID), so
// one feature's keys never collide with another's and an owner's files can be found together.
public interface IFileStorage
{
    // The origin (scheme, host and port) that signed URLs point at, which the browser must be
    // allowed to reach (the Content-Security-Policy adds it), or null when they're the app's own.
    string? Origin { get; }

    // A URL the browser PUTs one file's bytes to, valid for the given time. The upload must send
    // the returned headers, including this Content-Type.
    Task<SignedUpload> CreateUploadUrlAsync(string key, string contentType, TimeSpan lifetime, CancellationToken cancellationToken);

    // A URL the browser downloads the file from, valid for the given time. It always comes as an
    // attachment saved under fileName (Content-Disposition: attachment), so an uploaded HTML or
    // SVG file is saved rather than opened as a page on the store's address. An <img> still shows
    // a picture from it.
    Task<string> CreateDownloadUrlAsync(string key, string fileName, TimeSpan lifetime, CancellationToken cancellationToken);

    // Writes a file from the app itself (for example a resized picture), replacing any file with
    // that key.
    Task SaveAsync(string key, Stream content, string contentType, CancellationToken cancellationToken);

    // The file's contents, or null if there's no file with that key. Dispose the stream.
    Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken);

    // Moves a file to a new key, replacing any file there, and gives it this content type (where
    // the store keeps one). Does nothing if there's no file at the source. For an upload: once
    // moved, its signed upload URL can no longer change it.
    Task MoveAsync(string sourceKey, string destinationKey, string contentType, CancellationToken cancellationToken);

    // The file's size and content type, or null if there's no file with that key.
    Task<StoredFile?> GetInfoAsync(string key, CancellationToken cancellationToken);

    // Deletes the file; does nothing if there's no file with that key.
    Task DeleteAsync(string key, CancellationToken cancellationToken);

    // Deletes every file whose key starts with the prefix, such as "users/{id}/" when a user
    // deletes their account. The prefix is a key followed by '/'.
    Task DeleteAllAsync(string prefix, CancellationToken cancellationToken);
}

// Url may be relative to the app (local disk) or absolute (S3, Azure).
public record SignedUpload(string Url, IReadOnlyDictionary<string, string> Headers, DateTimeOffset ExpiresAt);

public record StoredFile(string Key, long Size, string ContentType);

public static class FileDownloads
{
    // The Content-Disposition header that makes a browser save a file as fileName. The name is
    // sent twice: as plain ASCII for old clients, and encoded (filename*) so any name survives.
    public static string AttachmentHeader(string fileName)
    {
        var name = string.IsNullOrWhiteSpace(fileName) ? "download" : fileName.Trim();
        var ascii = new string([.. name.Select(c => c is >= ' ' and < (char)127 and not '"' and not '\\' ? c : '_')]);
        return $"attachment; filename=\"{ascii}\"; filename*=UTF-8''{Uri.EscapeDataString(name)}";
    }
}
