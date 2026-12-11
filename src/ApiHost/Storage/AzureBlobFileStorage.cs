using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;
using Microsoft.Extensions.Options;

namespace ApiHost.Storage;

// Azure Blob Storage, which doesn't have the S3 API. Uses Microsoft's SDK (MIT); signed URLs are
// SAS URLs, signed with the account key from the connection string. The container is created on
// first use if it doesn't exist.
public sealed class AzureBlobFileStorage : IFileStorage
{
    private readonly BlobContainerClient _container;
    private readonly TimeProvider _clock;
    private volatile bool _containerExists;

    public AzureBlobFileStorage(IOptions<StorageOptions> options, TimeProvider clock)
    {
        var azure = options.Value.AzureBlob;
        if (string.IsNullOrWhiteSpace(azure.ConnectionString))
        {
            throw new InvalidOperationException("Storage:Provider is AzureBlob, so set Storage:AzureBlob:ConnectionString (see docs/file-storage.md).");
        }

        _container = new BlobContainerClient(azure.ConnectionString, azure.Container);
        _clock = clock;
        Origin = _container.Uri.GetLeftPart(UriPartial.Authority);
    }

    public string? Origin { get; }

    public async Task<SignedUpload> CreateUploadUrlAsync(string key, string contentType, TimeSpan lifetime, CancellationToken cancellationToken)
    {
        await EnsureContainerAsync(cancellationToken);
        var expiresAt = _clock.GetUtcNow() + lifetime;
        var url = Blob(key).GenerateSasUri(BlobSasPermissions.Create | BlobSasPermissions.Write, expiresAt);

        // Azure needs the blob type on every upload. (Unlike S3, a SAS URL can't require a
        // Content-Type, so MoveAsync sets it afterwards.)
        var headers = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Content-Type"] = contentType,
            ["x-ms-blob-type"] = "BlockBlob",
        };
        return new SignedUpload(url.ToString(), headers, expiresAt);
    }

    // The SAS sets the Content-Disposition Azure answers with (rscd), as part of what's signed.
    public Task<string> CreateDownloadUrlAsync(string key, string fileName, TimeSpan lifetime, CancellationToken cancellationToken)
    {
        var blob = Blob(key);
        var sas = new BlobSasBuilder(BlobSasPermissions.Read, _clock.GetUtcNow() + lifetime)
        {
            BlobContainerName = blob.BlobContainerName,
            BlobName = blob.Name,
            Resource = "b",
            ContentDisposition = FileDownloads.AttachmentHeader(fileName),
        };
        return Task.FromResult(blob.GenerateSasUri(sas).ToString());
    }

    public async Task SaveAsync(string key, Stream content, string contentType, CancellationToken cancellationToken)
    {
        await EnsureContainerAsync(cancellationToken);
        await Blob(key).UploadAsync(content, new BlobUploadOptions { HttpHeaders = new BlobHttpHeaders { ContentType = contentType } }, cancellationToken);
    }

    public async Task MoveAsync(string sourceKey, string destinationKey, string contentType, CancellationToken cancellationToken)
    {
        var destination = Blob(destinationKey);
        try
        {
            var copy = await destination.StartCopyFromUriAsync(Blob(sourceKey).Uri, cancellationToken: cancellationToken);
            await copy.WaitForCompletionAsync(cancellationToken);
        }
        catch (RequestFailedException exception) when (exception.Status == 404)
        {
            return;
        }

        // Whatever the browser said it uploaded.
        await destination.SetHttpHeadersAsync(new BlobHttpHeaders { ContentType = contentType }, cancellationToken: cancellationToken);
        await DeleteAsync(sourceKey, cancellationToken);
    }

    public async Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            var response = await Blob(key).DownloadStreamingAsync(cancellationToken: cancellationToken);
            return response.Value.Content;
        }
        catch (RequestFailedException exception) when (exception.Status == 404)
        {
            return null;
        }
    }

    public async Task<StoredFile?> GetInfoAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            var properties = await Blob(key).GetPropertiesAsync(cancellationToken: cancellationToken);
            return new StoredFile(key, properties.Value.ContentLength, properties.Value.ContentType ?? "application/octet-stream");
        }
        catch (RequestFailedException exception) when (exception.Status == 404)
        {
            return null;
        }
    }

    public async Task DeleteAsync(string key, CancellationToken cancellationToken)
        => await Blob(key).DeleteIfExistsAsync(cancellationToken: cancellationToken);

    public async Task DeleteAllAsync(string prefix, CancellationToken cancellationToken)
    {
        await foreach (var blob in _container.GetBlobsAsync(new GetBlobsOptions { Prefix = FileKeys.ValidatePrefix(prefix) }, cancellationToken))
        {
            await _container.DeleteBlobIfExistsAsync(blob.Name, cancellationToken: cancellationToken);
        }
    }

    private BlobClient Blob(string key) => _container.GetBlobClient(FileKeys.Validate(key));

    private async Task EnsureContainerAsync(CancellationToken cancellationToken)
    {
        if (!_containerExists)
        {
            await _container.CreateIfNotExistsAsync(cancellationToken: cancellationToken);
            _containerExists = true;
        }
    }
}
