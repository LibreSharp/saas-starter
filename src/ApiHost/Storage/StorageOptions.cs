namespace ApiHost.Storage;

public enum StorageProvider
{
    Local,
    S3,
    AzureBlob,
}

// The Storage section of the configuration. See docs/file-storage.md for each provider's settings.
public class StorageOptions
{
    public const string SectionName = "Storage";

    public StorageProvider Provider { get; set; } = StorageProvider.Local;

    public LocalStorageOptions Local { get; set; } = new();

    public S3StorageOptions S3 { get; set; } = new();

    public AzureBlobStorageOptions AzureBlob { get; set; } = new();
}

public class LocalStorageOptions
{
    // The folder files are kept in, relative to the app's folder unless absolute. In a container,
    // mount a volume here (deploy/docker-compose.yml does), or files are lost with the container.
    public string RootPath { get; set; } = "data/files";

    // The largest upload the app accepts through a signed URL. (With S3 and Azure the store takes
    // any size, so features check sizes after the upload; see IFileStorage.)
    public long MaxUploadBytes { get; set; } = 25 * 1024 * 1024;
}

public class S3StorageOptions
{
    // The store's endpoint, such as https://<account>.r2.cloudflarestorage.com or
    // https://s3.eu-central-003.backblazeb2.com. Leave empty for AWS S3 itself, which uses Region.
    public string? ServiceUrl { get; set; }

    // AWS: the bucket's region, such as eu-west-1. Other stores: whatever region they document
    // ("auto" for Cloudflare R2, "us-east-1" for most self-hosted stores).
    public string Region { get; set; } = "us-east-1";

    public string Bucket { get; set; } = string.Empty;

    // Leave both empty on AWS to use the SDK's usual sources (environment variables, an instance
    // or task role).
    public string? AccessKey { get; set; }

    public string? SecretKey { get; set; }

    // Puts the bucket in the URL's path (https://host/bucket/key) rather than its host name
    // (https://bucket.host/key). Self-hosted stores usually need this.
    public bool ForcePathStyle { get; set; }
}

public class AzureBlobStorageOptions
{
    // A connection string with the account key (signed URLs are signed with it).
    public string ConnectionString { get; set; } = string.Empty;

    public string Container { get; set; } = "files";
}
