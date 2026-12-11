using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Options;

namespace ApiHost.Storage;

// Keeps files in a folder on the server (Storage:Local:RootPath): no other service to run, which
// suits one app on one server. Signed URLs point at the app itself (/api/files, see
// LocalFileEndpoints), with the key, the operation and the expiry encrypted in the URL's token by
// ASP.NET Core Data Protection, so nobody can change them.
//
// Disk has nowhere to keep a file's content type, so it comes from the key's extension: give keys
// one (".png", ".pdf").
public sealed class LocalFileStorage : IFileStorage
{
    public const string Path = "/api/files";

    private static readonly FileExtensionContentTypeProvider ContentTypes = new();

    private readonly string _root;
    private readonly ITimeLimitedDataProtector _tokens;
    private readonly TimeProvider _clock;

    public LocalFileStorage(IOptions<StorageOptions> options, IHostEnvironment environment, IDataProtectionProvider dataProtection, TimeProvider clock)
    {
        // Without a trailing separator ("/app/data/files/" → "/app/data/files"), so the check in
        // FullPath matches the same folder however RootPath was written.
        _root = System.IO.Path.TrimEndingDirectorySeparator(
            System.IO.Path.GetFullPath(options.Value.Local.RootPath, environment.ContentRootPath));
        _tokens = dataProtection.CreateProtector("ApiHost.Storage.LocalFiles").ToTimeLimitedDataProtector();
        _clock = clock;
        MaxUploadBytes = options.Value.Local.MaxUploadBytes;
    }

    public long MaxUploadBytes { get; }

    public string? Origin => null;

    public Task<SignedUpload> CreateUploadUrlAsync(string key, string contentType, TimeSpan lifetime, CancellationToken cancellationToken)
    {
        var expiresAt = _clock.GetUtcNow() + lifetime;
        var token = _tokens.Protect(string.Join('\n', Operation.Upload, FileKeys.Validate(key), contentType), expiresAt);
        var headers = new Dictionary<string, string>(StringComparer.Ordinal) { ["Content-Type"] = contentType };
        return Task.FromResult(new SignedUpload($"{Path}?token={token}", headers, expiresAt));
    }

    public Task<string> CreateDownloadUrlAsync(string key, string fileName, TimeSpan lifetime, CancellationToken cancellationToken)
    {
        // The name goes in the token too, so nobody can change what the file is saved as. (It
        // can't contain a newline, which separates the token's parts.)
        var name = fileName.ReplaceLineEndings(" ");
        var token = _tokens.Protect(string.Join('\n', Operation.Download, FileKeys.Validate(key), name), _clock.GetUtcNow() + lifetime);
        return Task.FromResult($"{Path}?token={token}");
    }

    public async Task SaveAsync(string key, Stream content, string contentType, CancellationToken cancellationToken)
    {
        var path = FullPath(key);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);

        // Write to a temporary file first and then move it into place, so nobody ever reads half a
        // file. (Its name starts with '.', which no key can, so it can't clash with one.)
        var temporary = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path)!, $".{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                await content.CopyToAsync(file, cancellationToken);
            }

            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    // The content type comes from the key's extension, so there's none to set.
    public Task MoveAsync(string sourceKey, string destinationKey, string contentType, CancellationToken cancellationToken)
    {
        var source = FullPath(sourceKey);
        var destination = FullPath(destinationKey);
        if (File.Exists(source))
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(destination)!);
            File.Move(source, destination, overwrite: true);
        }

        return Task.CompletedTask;
    }

    public Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken)
    {
        var path = FullPath(key);
        Stream? stream = File.Exists(path)
            ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 81920, useAsync: true)
            : null;
        return Task.FromResult(stream);
    }

    public Task<StoredFile?> GetInfoAsync(string key, CancellationToken cancellationToken)
    {
        var file = new FileInfo(FullPath(key));
        return Task.FromResult(file.Exists ? new StoredFile(key, file.Length, ContentTypeOf(key)) : null);
    }

    public Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        // File.Delete ignores a missing file, but not a missing folder.
        var path = FullPath(key);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    public Task DeleteAllAsync(string prefix, CancellationToken cancellationToken)
    {
        var folder = FullPath(FileKeys.ValidatePrefix(prefix)[..^1]);
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }

        return Task.CompletedTask;
    }

    // What a signed URL's token allows, or null if it's not genuine or has expired.
    internal SignedRequest? ReadToken(string? token)
    {
        if (string.IsNullOrEmpty(token))
        {
            return null;
        }

        try
        {
            var parts = _tokens.Unprotect(token).Split('\n');
            return parts.Length == 3 && Enum.TryParse<Operation>(parts[0], out var operation) && FileKeys.IsValid(parts[1])
                ? new SignedRequest(operation, parts[1], parts[2])
                : null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    internal static string ContentTypeOf(string key)
        => ContentTypes.TryGetContentType(key, out var contentType) ? contentType : "application/octet-stream";

    private string FullPath(string key)
    {
        var path = System.IO.Path.GetFullPath(System.IO.Path.Combine(_root, FileKeys.Validate(key)));

        // FileKeys already rules out "..", so this can't happen; checked anyway, as the last line of
        // defence against reading or writing outside the folder.
        if (!path.StartsWith(_root + System.IO.Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new ArgumentException($"'{key}' is outside the storage folder.", nameof(key));
        }

        return path;
    }

    internal enum Operation
    {
        Upload,
        Download,
    }

    // Detail: the Content-Type an upload must have, or the name a download is saved as.
    internal sealed record SignedRequest(Operation Operation, string Key, string Detail);
}
