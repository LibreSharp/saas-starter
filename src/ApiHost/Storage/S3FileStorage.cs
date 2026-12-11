using System.Net;
using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;

namespace ApiHost.Storage;

// Any store with the S3 API: AWS S3, Cloudflare R2, Backblaze B2, Wasabi, Hetzner, DigitalOcean
// Spaces, Google Cloud Storage (its XML API with HMAC keys), and self-hosted SeaweedFS, Garage,
// Ceph or RustFS. Uses AWS's SDK (Apache-2.0) pointed at Storage:S3:ServiceUrl.
public sealed class S3FileStorage : IFileStorage, IDisposable
{
    private readonly AmazonS3Client _client;
    private readonly string _bucket;
    private readonly Protocol _protocol;
    private readonly TimeProvider _clock;

    public S3FileStorage(IOptions<StorageOptions> options, TimeProvider clock)
    {
        var s3 = options.Value.S3;
        if (string.IsNullOrWhiteSpace(s3.Bucket))
        {
            throw new InvalidOperationException("Storage:Provider is S3, so set Storage:S3:Bucket (see docs/file-storage.md).");
        }

        var config = new AmazonS3Config
        {
            ForcePathStyle = s3.ForcePathStyle,

            // Since 2025 the SDK adds checksums to every upload and checks them on every download
            // by default. Many S3-compatible stores reject or don't send them, so only use them
            // where the S3 API requires them.
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
        };

        if (string.IsNullOrWhiteSpace(s3.ServiceUrl))
        {
            config.RegionEndpoint = RegionEndpoint.GetBySystemName(s3.Region);
        }
        else
        {
            config.ServiceURL = s3.ServiceUrl;
            config.AuthenticationRegion = s3.Region;
        }

        _client = string.IsNullOrEmpty(s3.AccessKey)
            ? new AmazonS3Client(config)
            : new AmazonS3Client(new BasicAWSCredentials(s3.AccessKey, s3.SecretKey), config);
        _bucket = s3.Bucket;
        _protocol = s3.ServiceUrl?.StartsWith("http://", StringComparison.OrdinalIgnoreCase) == true ? Protocol.HTTP : Protocol.HTTPS;
        _clock = clock;

        // Where signed URLs point: the same for every key, so work it out once from one of them.
        Origin = new Uri(Presign("origin", HttpVerb.GET, TimeSpan.FromMinutes(1), contentType: null, downloadName: null)).GetLeftPart(UriPartial.Authority);
    }

    public string? Origin { get; }

    public Task<SignedUpload> CreateUploadUrlAsync(string key, string contentType, TimeSpan lifetime, CancellationToken cancellationToken)
    {
        // The Content-Type is signed, so the upload must send exactly this one.
        var url = Presign(FileKeys.Validate(key), HttpVerb.PUT, lifetime, contentType, downloadName: null);
        var headers = new Dictionary<string, string>(StringComparer.Ordinal) { ["Content-Type"] = contentType };
        return Task.FromResult(new SignedUpload(url, headers, _clock.GetUtcNow() + lifetime));
    }

    // The store sends the Content-Disposition the URL asks for (response-content-disposition),
    // which is signed with the rest of the URL.
    public Task<string> CreateDownloadUrlAsync(string key, string fileName, TimeSpan lifetime, CancellationToken cancellationToken)
        => Task.FromResult(Presign(FileKeys.Validate(key), HttpVerb.GET, lifetime, contentType: null, downloadName: fileName));

    public async Task SaveAsync(string key, Stream content, string contentType, CancellationToken cancellationToken)
    {
        // The SDK must know the length up front; files the app writes itself are small, so buffer
        // a stream that can't tell.
        var body = content;
        if (!content.CanSeek)
        {
            body = new MemoryStream();
            await content.CopyToAsync(body, cancellationToken);
            body.Position = 0;
        }

        try
        {
            await _client.PutObjectAsync(new PutObjectRequest
            {
                BucketName = _bucket,
                Key = FileKeys.Validate(key),
                InputStream = body,
                ContentType = contentType,
                AutoCloseStream = false,
            }, cancellationToken);
        }
        finally
        {
            if (!ReferenceEquals(body, content))
            {
                await body.DisposeAsync();
            }
        }
    }

    // The copy keeps the source's content type, which the signed upload had to send.
    public async Task MoveAsync(string sourceKey, string destinationKey, string contentType, CancellationToken cancellationToken)
    {
        try
        {
            await _client.CopyObjectAsync(new CopyObjectRequest
            {
                SourceBucket = _bucket,
                SourceKey = FileKeys.Validate(sourceKey),
                DestinationBucket = _bucket,
                DestinationKey = FileKeys.Validate(destinationKey),
            }, cancellationToken);
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return;
        }

        await DeleteAsync(sourceKey, cancellationToken);
    }

    public async Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            // Disposing the stream closes the response.
            var response = await _client.GetObjectAsync(_bucket, FileKeys.Validate(key), cancellationToken);
            return response.ResponseStream;
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<StoredFile?> GetInfoAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            var metadata = await _client.GetObjectMetadataAsync(_bucket, FileKeys.Validate(key), cancellationToken);
            return new StoredFile(key, metadata.ContentLength, metadata.Headers.ContentType ?? "application/octet-stream");
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task DeleteAsync(string key, CancellationToken cancellationToken)
        => await _client.DeleteObjectAsync(_bucket, FileKeys.Validate(key), cancellationToken);

    public async Task DeleteAllAsync(string prefix, CancellationToken cancellationToken)
    {
        var request = new ListObjectsV2Request { BucketName = _bucket, Prefix = FileKeys.ValidatePrefix(prefix) };
        ListObjectsV2Response response;
        do
        {
            response = await _client.ListObjectsV2Async(request, cancellationToken);

            // One at a time rather than DeleteObjects: some S3-compatible stores require a
            // checksum on batch deletes that others reject. An owner has few files.
            foreach (var file in response.S3Objects ?? [])
            {
                await _client.DeleteObjectAsync(_bucket, file.Key, cancellationToken);
            }

            request.ContinuationToken = response.NextContinuationToken;
        }
        while (response.IsTruncated == true);
    }

    public void Dispose() => _client.Dispose();

    private string Presign(string key, HttpVerb verb, TimeSpan lifetime, string? contentType, string? downloadName)
    {
        var request = new GetPreSignedUrlRequest
        {
            BucketName = _bucket,
            Key = key,
            Verb = verb,
            Expires = (_clock.GetUtcNow() + lifetime).UtcDateTime,
            ContentType = contentType,
            Protocol = _protocol,
        };
        if (downloadName is not null)
        {
            request.ResponseHeaderOverrides.ContentDisposition = FileDownloads.AttachmentHeader(downloadName);
        }

        return _client.GetPreSignedURL(request);
    }
}
