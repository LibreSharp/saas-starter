using System.Net;
using System.Net.Http.Headers;
using Amazon.Runtime;
using Amazon.S3;
using ApiHost.Security;
using ApiHost.Storage;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Testcontainers.Azurite;

namespace ApiHost.Tests;

// What every IFileStorage must do, run against each provider: local disk (through the app, whose
// /api/files endpoints serve its signed URLs), S3 (SeaweedFS) and Azure Blob (Azurite).
public abstract class FileStorageContract
{
    protected static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4];

    protected abstract IFileStorage Storage { get; }

    // Sends requests to signed URLs, as a browser would.
    protected abstract HttpClient Browser { get; }

    protected static string NewKey(string name = "file.png") => $"tests/{Guid.NewGuid():N}/{name}";

    [Fact]
    public async Task moves_a_file_and_ignores_a_missing_one()
    {
        var source = NewKey();
        var destination = NewKey();
        await Storage.SaveAsync(source, new MemoryStream(Png), "image/png", CancellationToken.None);

        await Storage.MoveAsync(source, destination, "image/png", CancellationToken.None);
        await Storage.MoveAsync(source, destination, "image/png", CancellationToken.None);

        Assert.Null(await Storage.GetInfoAsync(source, CancellationToken.None));
        Assert.Equal(new StoredFile(destination, Png.Length, "image/png"), await Storage.GetInfoAsync(destination, CancellationToken.None));
    }

    [Fact]
    public async Task saves_a_file_and_reads_it_back()
    {
        var key = NewKey();
        await Storage.SaveAsync(key, new MemoryStream(Png), "image/png", CancellationToken.None);

        var info = await Storage.GetInfoAsync(key, CancellationToken.None);
        Assert.Equal(new StoredFile(key, Png.Length, "image/png"), info);

        await using var stream = await Storage.OpenReadAsync(key, CancellationToken.None);
        Assert.NotNull(stream);
        Assert.Equal(Png, await ReadAllAsync(stream));
    }

    [Fact]
    public async Task saving_again_replaces_the_file()
    {
        var key = NewKey();
        await Storage.SaveAsync(key, new MemoryStream(Png), "image/png", CancellationToken.None);
        await Storage.SaveAsync(key, new MemoryStream([1, 2, 3]), "image/png", CancellationToken.None);

        Assert.Equal(3, (await Storage.GetInfoAsync(key, CancellationToken.None))!.Size);
    }

    [Fact]
    public async Task deletes_a_file()
    {
        var key = NewKey();
        await Storage.SaveAsync(key, new MemoryStream(Png), "image/png", CancellationToken.None);

        await Storage.DeleteAsync(key, CancellationToken.None);

        Assert.Null(await Storage.GetInfoAsync(key, CancellationToken.None));
    }

    [Fact]
    public async Task deletes_every_file_under_a_prefix_and_nothing_else()
    {
        var owner = $"tests/{Guid.NewGuid():N}";
        string[] keys = [$"{owner}/a.png", $"{owner}/folder/b.png"];
        var neighbour = $"{owner}-other/c.png";
        foreach (var key in keys.Append(neighbour))
        {
            await Storage.SaveAsync(key, new MemoryStream(Png), "image/png", CancellationToken.None);
        }

        await Storage.DeleteAllAsync($"{owner}/", CancellationToken.None);

        foreach (var key in keys)
        {
            Assert.Null(await Storage.GetInfoAsync(key, CancellationToken.None));
        }

        Assert.NotNull(await Storage.GetInfoAsync(neighbour, CancellationToken.None));

        // Nothing left to delete is fine too.
        await Storage.DeleteAllAsync($"{owner}/", CancellationToken.None);
    }

    [Theory]
    [InlineData("users")]
    [InlineData("../")]
    [InlineData("/")]
    public async Task rejects_prefixes_that_arent_a_folder(string prefix)
        => await Assert.ThrowsAsync<ArgumentException>(() => Storage.DeleteAllAsync(prefix, CancellationToken.None));

    [Fact]
    public async Task a_missing_file_has_no_info_or_contents_and_deleting_it_does_nothing()
    {
        var key = NewKey();

        Assert.Null(await Storage.GetInfoAsync(key, CancellationToken.None));
        Assert.Null(await Storage.OpenReadAsync(key, CancellationToken.None));
        await Storage.DeleteAsync(key, CancellationToken.None);
    }

    [Fact]
    public async Task the_browser_uploads_and_downloads_with_signed_urls()
    {
        var key = NewKey();
        var upload = await Storage.CreateUploadUrlAsync(key, "image/png", TimeSpan.FromMinutes(5), CancellationToken.None);

        using var put = await Browser.SendAsync(UploadRequest(upload, Png), TestContext.Current.CancellationToken);
        Assert.True(put.IsSuccessStatusCode, $"Upload failed: {(int)put.StatusCode} {await put.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)}");
        Assert.Equal(new StoredFile(key, Png.Length, "image/png"), await Storage.GetInfoAsync(key, CancellationToken.None));

        var download = await Storage.CreateDownloadUrlAsync(key, "file.png", TimeSpan.FromMinutes(5), CancellationToken.None);
        Assert.Equal(Png, await Browser.GetByteArrayAsync(download, TestContext.Current.CancellationToken));
    }

    // Every provider: an uploaded HTML or SVG file is saved, never opened as a page on the store's
    // address (where it could pose as the app). Pictures in an <img> still show.
    [Theory]
    [InlineData("page.html", "text/html")]
    [InlineData("drawing.svg", "image/svg+xml")]
    [InlineData("photo.png", "image/png")]
    public async Task downloads_are_attachments_saved_under_the_given_name(string name, string contentType)
    {
        var key = NewKey(name);
        await Storage.SaveAsync(key, new MemoryStream("<script>alert(1)</script>"u8.ToArray()), contentType, CancellationToken.None);

        using var response = await Browser.GetAsync(await Storage.CreateDownloadUrlAsync(key, "Q3 report – final.pdf", TimeSpan.FromMinutes(5), CancellationToken.None), TestContext.Current.CancellationToken);

        Assert.True(response.IsSuccessStatusCode, $"Download failed: {(int)response.StatusCode}");
        var disposition = response.Content.Headers.ContentDisposition;
        Assert.Equal("attachment", disposition?.DispositionType);
        Assert.Equal("Q3 report – final.pdf", disposition?.FileNameStar);
    }

    [Theory]
    [InlineData("../secret.txt")]
    [InlineData("a/../../secret.txt")]
    [InlineData(".hidden")]
    [InlineData("a//b.png")]
    [InlineData("/a.png")]
    [InlineData("a b.png")]
    [InlineData("a\\b.png")]
    [InlineData("")]
    public async Task rejects_keys_that_could_escape_or_differ_between_providers(string key)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => Storage.SaveAsync(key, new MemoryStream(Png), "image/png", CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => Storage.CreateUploadUrlAsync(key, "image/png", TimeSpan.FromMinutes(5), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => Storage.GetInfoAsync(key, CancellationToken.None));
    }

    // A PUT to a signed upload URL with its headers (Content-Type goes on the body).
    protected static HttpRequestMessage UploadRequest(SignedUpload upload, byte[] bytes, string? contentType = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, upload.Url) { Content = new ByteArrayContent(bytes) };
        foreach (var (name, value) in upload.Headers)
        {
            if (name == "Content-Type")
            {
                request.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType ?? value);
            }
            else
            {
                request.Headers.TryAddWithoutValidation(name, value);
            }
        }

        return request;
    }

    private static async Task<byte[]> ReadAllAsync(Stream stream)
    {
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer);
        return buffer.ToArray();
    }
}

[Collection("api")]
public class LocalFileStorageTests(AppFixture fixture) : FileStorageContract
{
    // The app's own storage, inside the fixture's fault-injecting wrapper.
    protected override IFileStorage Storage => fixture.Host.Services.GetRequiredService<IFileStorage>();

    protected override HttpClient Browser { get; } = fixture.Host.Server.CreateClient();

    [Fact]
    public void is_the_default_provider()
    {
        var registered = fixture.Host.Services.GetRequiredService<IOptions<StorageOptions>>().Value.Provider;
        Assert.Equal(StorageProvider.Local, registered);
        Assert.NotNull(fixture.Host.Services.GetRequiredService<LocalFileStorage>());
        Assert.Null(Storage.Origin);
    }

    [Theory]
    [InlineData("files")]
    [InlineData("files/")]
    [InlineData("files//")]
    public async Task the_folder_works_however_its_path_ends(string rootPath)
    {
        var folder = Path.Combine(Path.GetTempPath(), $"storage-{Guid.NewGuid():N}");
        try
        {
            var storage = new LocalFileStorage(
                Options.Create(new StorageOptions { Local = new LocalStorageOptions { RootPath = rootPath } }),
                new FolderEnvironment(folder),
                new Microsoft.AspNetCore.DataProtection.EphemeralDataProtectionProvider(),
                TimeProvider.System);
            var key = NewKey();

            await storage.SaveAsync(key, new MemoryStream(Png), "image/png", CancellationToken.None);

            Assert.Equal(Png.Length, (await storage.GetInfoAsync(key, CancellationToken.None))?.Size);
            Assert.True(File.Exists(Path.Combine(folder, "files", key)));
            await storage.DeleteAllAsync("tests/", CancellationToken.None);
            Assert.Null(await storage.GetInfoAsync(key, CancellationToken.None));
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    private sealed class FolderEnvironment(string contentRoot) : Microsoft.Extensions.Hosting.IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "tests";
        public string ContentRootPath { get; set; } = contentRoot;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = new Microsoft.Extensions.FileProviders.NullFileProvider();
    }

    [Fact]
    public async Task an_expired_upload_link_is_refused()
    {
        var upload = await Storage.CreateUploadUrlAsync(NewKey(), "image/png", TimeSpan.FromSeconds(-1), CancellationToken.None);

        using var response = await Browser.SendAsync(UploadRequest(upload, Png), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task a_changed_token_is_refused()
    {
        var upload = await Storage.CreateUploadUrlAsync(NewKey(), "image/png", TimeSpan.FromMinutes(5), CancellationToken.None);

        using var response = await Browser.SendAsync(UploadRequest(upload with { Url = upload.Url[..^4] + "AAAA" }, Png), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task a_download_link_cant_upload()
    {
        var key = NewKey();
        var download = await Storage.CreateDownloadUrlAsync(key, "file.png", TimeSpan.FromMinutes(5), CancellationToken.None);
        var upload = new SignedUpload(download, new Dictionary<string, string>(StringComparer.Ordinal) { ["Content-Type"] = "image/png" }, DateTimeOffset.UtcNow);

        using var response = await Browser.SendAsync(UploadRequest(upload, Png), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Null(await Storage.GetInfoAsync(key, CancellationToken.None));
    }

    [Fact]
    public async Task the_upload_must_have_the_signed_content_type()
    {
        var key = NewKey();
        var upload = await Storage.CreateUploadUrlAsync(key, "image/png", TimeSpan.FromMinutes(5), CancellationToken.None);

        using var response = await Browser.SendAsync(UploadRequest(upload, Png, contentType: "text/html"), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(await Storage.GetInfoAsync(key, CancellationToken.None));
    }

    [Fact]
    public async Task an_upload_over_the_limit_is_refused()
    {
        var key = NewKey();
        var upload = await Storage.CreateUploadUrlAsync(key, "image/png", TimeSpan.FromMinutes(5), CancellationToken.None);

        using var response = await Browser.SendAsync(UploadRequest(upload, new byte[AppFixture.MaxUploadBytes + 1]), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Null(await Storage.GetInfoAsync(key, CancellationToken.None));
    }

    [Fact]
    public async Task nothing_stored_can_run_even_if_opened()
    {
        var key = NewKey("page.html");
        await Storage.SaveAsync(key, new MemoryStream("<script>alert(1)</script>"u8.ToArray()), "text/html", CancellationToken.None);

        using var response = await Browser.GetAsync(await Storage.CreateDownloadUrlAsync(key, "page.html", TimeSpan.FromMinutes(5), CancellationToken.None), TestContext.Current.CancellationToken);

        Assert.Equal("default-src 'none'; sandbox", response.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Fact]
    public async Task a_download_link_for_a_missing_file_is_not_found()
    {
        using var response = await Browser.GetAsync(await Storage.CreateDownloadUrlAsync(NewKey(), "file.png", TimeSpan.FromMinutes(5), CancellationToken.None), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public void the_content_security_policy_lets_the_browser_reach_a_storage_origin()
    {
        var policy = SecurityHeaders.ContentSecurityPolicy(new ContentSources([], ["https://files.example.com"], ["https://files.example.com"]), []);

        Assert.Contains("img-src 'self' data: https://files.example.com;", policy);
        Assert.Contains("connect-src 'self' https://files.example.com;", policy);
    }
}

// SeaweedFS (Apache-2.0), the S3-compatible store in docker-compose.yml.
public class S3FileStorageTests(SeaweedFsFixture seaweed) : FileStorageContract, IClassFixture<SeaweedFsFixture>
{
    protected override IFileStorage Storage => seaweed.Storage;

    protected override HttpClient Browser => seaweed.Browser;

    [Fact]
    public void signed_urls_point_at_the_store()
        => Assert.Equal(seaweed.ServiceUrl, Storage.Origin);

    [Fact]
    public async Task the_upload_must_have_the_signed_content_type()
    {
        var key = NewKey();
        var upload = await Storage.CreateUploadUrlAsync(key, "image/png", TimeSpan.FromMinutes(5), CancellationToken.None);

        using var response = await Browser.SendAsync(UploadRequest(upload, Png, contentType: "text/html"), TestContext.Current.CancellationToken);

        Assert.False(response.IsSuccessStatusCode);
        Assert.Null(await Storage.GetInfoAsync(key, CancellationToken.None));
    }
}

// Azurite (MIT), Microsoft's Azure Storage emulator.
public class AzureBlobFileStorageTests(AzuriteFixture azurite) : FileStorageContract, IClassFixture<AzuriteFixture>
{
    protected override IFileStorage Storage => azurite.Storage;

    protected override HttpClient Browser => azurite.Browser;

    [Fact]
    public void signed_urls_point_at_the_store()
        => Assert.StartsWith("http://", Storage.Origin);
}

public sealed class SeaweedFsFixture : IAsyncLifetime
{
    private const string AccessKey = "test-access-key";
    private const string SecretKey = "test-secret-key";
    private const string Bucket = "files";

    private readonly IContainer _container = new ContainerBuilder("chrislusf/seaweedfs:4.56")
        .WithCommand("mini", "-dir=/data")
        .WithEnvironment("AWS_ACCESS_KEY_ID", AccessKey)
        .WithEnvironment("AWS_SECRET_ACCESS_KEY", SecretKey)
        .WithPortBinding(8333, assignRandomHostPort: true)
        // The S3 API answers unsigned requests with 403 once it's up.
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(request => request.ForPort(8333).ForStatusCode(HttpStatusCode.Forbidden)))
        .Build();

    public IFileStorage Storage { get; private set; } = null!;

    public HttpClient Browser { get; } = new();

    public string ServiceUrl => $"http://{_container.Hostname}:{_container.GetMappedPublicPort(8333)}";

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();

        var config = new AmazonS3Config { ServiceURL = ServiceUrl, ForcePathStyle = true, AuthenticationRegion = "us-east-1" };
        using var client = new AmazonS3Client(new BasicAWSCredentials(AccessKey, SecretKey), config);
        await client.PutBucketAsync(Bucket);

        Storage = new S3FileStorage(Options.Create(new StorageOptions
        {
            Provider = StorageProvider.S3,
            S3 = new S3StorageOptions { ServiceUrl = ServiceUrl, Bucket = Bucket, AccessKey = AccessKey, SecretKey = SecretKey, ForcePathStyle = true },
        }), TimeProvider.System);
    }

    public async ValueTask DisposeAsync()
    {
        (Storage as IDisposable)?.Dispose();
        Browser.Dispose();
        await _container.DisposeAsync();
    }
}

public sealed class AzuriteFixture : IAsyncLifetime
{
    private readonly AzuriteContainer _container = new AzuriteBuilder("mcr.microsoft.com/azure-storage/azurite:3.38.0").Build();

    public IFileStorage Storage { get; private set; } = null!;

    public HttpClient Browser { get; } = new();

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();
        Storage = new AzureBlobFileStorage(Options.Create(new StorageOptions
        {
            Provider = StorageProvider.AzureBlob,
            AzureBlob = new AzureBlobStorageOptions { ConnectionString = _container.GetConnectionString(), Container = "files" },
        }), TimeProvider.System);
    }

    public async ValueTask DisposeAsync()
    {
        Browser.Dispose();
        await _container.DisposeAsync();
    }
}
