#if (Identity)
using System.Collections.Concurrent;
using System.Net;
using System.Text.RegularExpressions;
using ApiHost.Identity.Email;
using ApiHost.Features.Auth;
using ApiHost.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Wolverine.Tracking;
#endif
using Alba;
using ApiHost.Storage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace ApiHost.Tests;

public class AppFixture : IAsyncLifetime
{
    private PostgreSqlContainer _postgres = null!;

    public IAlbaHost Host { get; private set; } = null!;

    public const int MaxUploadBytes = 64 * 1024;

    public const int MaxAttachmentBytes = 1024;

    public const int MaxAttachmentsPerTodo = 3;

    public FaultyFileStorage Storage { get; } = new();

    private string StorageRoot { get; } = Path.Combine(Path.GetTempPath(), $"apihost-tests-{Guid.NewGuid():N}");

    public async ValueTask InitializeAsync()
    {
        _postgres = new PostgreSqlBuilder("postgres:19-alpine").Build();
        await _postgres.StartAsync();

        // Failed file deletions are retried within a test, not a minute later in someone else's.
        DeleteStoredFilesHandler.RetryDelays = [TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(500), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2)];

        Host = await AlbaHost.For<Program>(builder =>
        {
            builder.UseEnvironment("Development");

            // Files go to a folder of their own, deleted afterwards, with a small upload limit
            // (LocalFileStorageTests).
            // English and Thai: the tests give Thai a few texts of its own (LocalizationTests).
            builder.UseSetting("Localization:Languages:0", "en");
            builder.UseSetting("Localization:Languages:1", "th");
            builder.UseSetting("Localization:Languages:2", "zh");
            builder.UseSetting("Storage:Local:RootPath", StorageRoot);
            builder.UseSetting("Storage:Local:MaxUploadBytes", MaxUploadBytes.ToString(System.Globalization.CultureInfo.InvariantCulture));

            // Todo attachment limits small enough to reach in a test (TodoAttachmentTests). The size
            // is below the storage's own limit, so the app's check after the upload is what's tested.
            builder.UseSetting("Attachments:MaxBytes", MaxAttachmentBytes.ToString(System.Globalization.CultureInfo.InvariantCulture));
            builder.UseSetting("Attachments:MaxPerTodo", MaxAttachmentsPerTodo.ToString(System.Globalization.CultureInfo.InvariantCulture));

            // The app's storage, wrapped so a test can make it fail (an outage) for some keys.
            builder.ConfigureServices(services =>
            {
                var registered = services.Last(d => d.ServiceType == typeof(IFileStorage));
                services.Remove(registered);
                services.AddSingleton<IFileStorage>(sp => Storage.Wrap((IFileStorage)registered.ImplementationFactory!(sp)));
            });
#if (Identity)
            // Keep account emails instead of sending them, so tests can follow their links.
            builder.ConfigureServices(services => services.AddSingleton<IEmailSender>(Emails));

            // Turns on "Continue with Google" with made-up credentials, so the sign-in redirect can be
            // tested; nothing ever contacts Google. GitHub stays off.
            builder.UseSetting("Authentication:Google:ClientId", "test-client-id");
            builder.UseSetting("Authentication:Google:ClientSecret", "test-client-secret");

            // Breached passwords are refused, checked with a fake of the outside service
            // (AccountProtectionTests).
            builder.UseSetting("Accounts:RejectBreachedPasswords", "true");
            builder.ConfigureServices(services => services.AddHttpClient<BreachedPasswordValidator>()
                .ConfigurePrimaryHttpMessageHandler(PwnedPasswords.CreateHandler));
#endif
#if (Saas)
            UseSaasFakes(builder);
#endif
#if (IsMarten)
            builder.UseSetting("ConnectionStrings:Marten", _postgres.GetConnectionString());
#elif (IsEfCore)
            builder.UseSetting("ConnectionStrings:Postgres", _postgres.GetConnectionString());
#endif
        });
    }

#if (Saas)
    // Outside services and limits that only apps with organisations have.
    private void UseSaasFakes(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        // Few enough pending invitations to reach the limit in a test (OrganisationTests).
        builder.UseSetting("Organisations:MaxPendingInvitations", "3");

        // A fake payment provider instead of Stripe (PaymentTests).
        builder.ConfigureServices(services => services.AddSingleton<ApiHost.Billing.Payments.IPaymentProvider>(Payments));

        // A source of incoming webhooks, with a made-up signing secret (WebhookTests).
        builder.UseSetting("Webhooks:Incoming:Secrets:example", IncomingWebhookSecret);

        // A fake receiver instead of the internet for outgoing webhooks (WebhookTests).
        builder.ConfigureServices(services => services.AddHttpClient(ApiHost.Integrations.Webhooks.WebhookSender.ClientName)
            .ConfigurePrimaryHttpMessageHandler(Webhooks.CreateHandler));

        // And for the descriptions AI assistants publish about themselves (OAuthTests).
        builder.ConfigureServices(services => services.AddHttpClient(ApiHost.Integrations.OAuth.ClientMetadataDocuments.ClientName)
            .ConfigurePrimaryHttpMessageHandler(ClientDocuments.CreateHandler));
    }

    public FakePaymentProvider Payments { get; } = new();

    public FakeWebhookReceiver Webhooks { get; } = new();

    public FakeClientDocuments ClientDocuments { get; } = new();

    public const string IncomingWebhookSecret = "whsec_MfKQ9r8GKYqrTwjUPD8ILPZIo2LaLaSw";

#endif
#if (Identity)
    public CapturedEmails Emails { get; } = new();

    public FakePwnedPasswords PwnedPasswords { get; } = new();

    // Registers a user and confirms their email with the link from the confirmation email, as a
    // person would, so they can log in.
    public async Task RegisterConfirmedUserAsync(string email, string password)
    {
        // Waits for the confirmation email, which is sent in the background. Signing up sets off
        // several messages (with organisations, a new organisation and its trial too), which can
        // take longer than Wolverine's default 5 seconds on a busy CI runner.
        await Host.ExecuteAndWaitAsync(() => Host.Scenario(s =>
        {
            s.Post.Json(new RegisterRequest(email, password)).ToUrl("/api/auth/register");
            s.StatusCodeShouldBe(HttpStatusCode.Created);
        }), timeoutInMilliseconds: 30_000);

        var query = Emails.LinkQuery(email, "/confirm-email");
        await Host.Scenario(s =>
        {
            s.Post.Json(new ConfirmEmailRequest(query["userId"]!, query["token"]!)).ToUrl("/api/auth/confirm-email");
            s.StatusCodeShouldBe(HttpStatusCode.NoContent);
        });
    }

    // Registers a fresh, confirmed user and returns an access token for them.
    public async Task<string> CreateUserAndGetAccessTokenAsync()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        const string password = "P@ssword123!";

        await RegisterConfirmedUserAsync(email, password);

        var login = await Host.Scenario(s =>
        {
            s.Post.Json(new LoginRequest(email, password)).ToUrl("/api/auth/login");
            s.StatusCodeShouldBeOk();
        });

        return login.ReadAsJson<LoginResponse>()!.AccessToken;
    }

#endif
    public async ValueTask DisposeAsync()
    {
        await Host.DisposeAsync();
        await _postgres.DisposeAsync();
        if (Directory.Exists(StorageRoot))
        {
            Directory.Delete(StorageRoot, recursive: true);
        }
    }
}

#if (Identity)
// Records emails instead of sending them.
public partial class CapturedEmails : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> _sent = new();

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        _sent.Enqueue(message);
        return Task.CompletedTask;
    }

    public IReadOnlyList<EmailMessage> SentTo(string email)
        => _sent.Where(m => string.Equals(m.To, email, StringComparison.OrdinalIgnoreCase)).ToList();

    // The most recent link to the given client page (such as "/reset-password") emailed to this
    // address, or null if there is none.
    public Uri? LinkFor(string email, string page)
        => SentTo(email)
            .SelectMany(m => LinkPattern().Matches(m.TextBody).Select(match => new Uri(match.Value)))
            .LastOrDefault(uri => uri.AbsolutePath == page);

    // The query string of that link (for example its token), failing the test if there's no link.
    public IDictionary<string, Microsoft.Extensions.Primitives.StringValues> LinkQuery(string email, string page)
        => QueryHelpers.ParseQuery((LinkFor(email, page) ?? throw new InvalidOperationException($"No {page} link was emailed to {email}")).Query);

    [GeneratedRegex(@"https?://\S+", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex LinkPattern();
}

#endif
// Passes everything to the app's real storage, except that FailUnder makes every operation on keys
// under a prefix throw, as an unreachable store would.
public sealed class FaultyFileStorage : IFileStorage
{
    private IFileStorage _inner = null!;
    private volatile string? _failing;
    private int _failures;

    // How many operations have failed because of FailUnder.
    public int Failures => Volatile.Read(ref _failures);

    public IFileStorage Wrap(IFileStorage inner)
    {
        _inner = inner;
        return this;
    }

    // Until the returned object is disposed.
    public IDisposable FailUnder(string prefix)
    {
        _failing = prefix;
        return new Restore(this);
    }

    public string? Origin => _inner.Origin;

    public Task<SignedUpload> CreateUploadUrlAsync(string key, string contentType, TimeSpan lifetime, CancellationToken cancellationToken)
        => _inner.CreateUploadUrlAsync(key, contentType, lifetime, cancellationToken);

    public Task<string> CreateDownloadUrlAsync(string key, string fileName, TimeSpan lifetime, CancellationToken cancellationToken)
        => _inner.CreateDownloadUrlAsync(key, fileName, lifetime, cancellationToken);

    public Task SaveAsync(string key, Stream content, string contentType, CancellationToken cancellationToken)
        => Fails(key) ? Unreachable(key) : _inner.SaveAsync(key, content, contentType, cancellationToken);

    public Task MoveAsync(string sourceKey, string destinationKey, string contentType, CancellationToken cancellationToken)
        => Fails(sourceKey) ? Unreachable(sourceKey) : _inner.MoveAsync(sourceKey, destinationKey, contentType, cancellationToken);

    public Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken)
        => _inner.OpenReadAsync(key, cancellationToken);

    public Task<StoredFile?> GetInfoAsync(string key, CancellationToken cancellationToken)
        => _inner.GetInfoAsync(key, cancellationToken);

    public Task DeleteAsync(string key, CancellationToken cancellationToken)
        => Fails(key) ? Unreachable(key) : _inner.DeleteAsync(key, cancellationToken);

    public Task DeleteAllAsync(string prefix, CancellationToken cancellationToken)
        => Fails(prefix) ? Unreachable(prefix) : _inner.DeleteAllAsync(prefix, cancellationToken);

    private bool Fails(string key)
    {
        var fails = _failing is { } prefix && key.StartsWith(prefix, StringComparison.Ordinal);
        if (fails)
        {
            Interlocked.Increment(ref _failures);
        }

        return fails;
    }

    private static Task Unreachable(string key) => Task.FromException(new IOException($"Storage is unreachable (test) for {key}"));

    private sealed class Restore(FaultyFileStorage storage) : IDisposable
    {
        public void Dispose() => storage._failing = null;
    }
}

[CollectionDefinition("api")]
public class ApiCollection : ICollectionFixture<AppFixture>;
