using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ApiHost.Integrations.Webhooks;
using Microsoft.Extensions.Caching.Memory;

namespace ApiHost.Integrations.OAuth;

// Client ID Metadata Documents (draft-ietf-oauth-client-id-metadata-document), which the MCP
// specification recommends over registering: the client_id is an https address, and the JSON there
// says who the client is and where it may send people back to. Nothing is registered or stored.
//
// The address is whatever the client sends, so it's fetched like a webhook is sent: only to public
// addresses, without redirects, quickly and only so much of it. It's only fetched for a signed-in
// person on the consent page, so nobody can make the app fetch things without an account.
public sealed class ClientMetadataDocuments(IHttpClientFactory clients, TimeProvider clock) : IDisposable
{
    public const string ClientName = "client-metadata";

    private const int MaxBytes = 5 * 1024;
    private const int MaxNameLength = 200;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    // How long a document is reused: what its Cache-Control says, within these.
    private static readonly TimeSpan DefaultCacheTime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan MaxCacheTime = TimeSpan.FromHours(24);

    // Its own, with a limit, so made-up addresses can't use up the memory.
    private readonly MemoryCache cache = new(new MemoryCacheOptions { SizeLimit = 1000 });

    public static void Add(IServiceCollection services)
    {
        services.AddSingleton<ClientMetadataDocuments>();
        services.AddHttpClient(ClientName).ConfigurePrimaryHttpMessageHandler(() => PrivateNetworks.PublicOnlyHandler());
    }

    // The client the document at this address describes, or what's wrong, for the person to read.
    // Only valid documents are remembered.
    public async Task<(OAuthClient? Client, OAuthProblem? Problem)> FindAsync(string clientId, CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(clientId, out OAuthClient? cached))
        {
            return (cached, null);
        }

        using var timeout = new CancellationTokenSource(Timeout, clock);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, clientId);
            request.Headers.Accept.ParseAdd("application/json");
            using var response = await clients.CreateClient(ClientName).SendAsync(request, HttpCompletionOption.ResponseHeadersRead, either.Token);
            if (response.StatusCode != System.Net.HttpStatusCode.OK
                || await ReadAsync(response.Content, either.Token) is not { } json
                || Parse(clientId, json) is not { } client)
            {
                return (null, Unusable);
            }

            Remember(clientId, client, response.Headers.CacheControl);
            return (client, null);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            return (null, new OAuthProblem("temporarily_unavailable", "This app's description couldn't be fetched. Try again later."));
        }
    }

    private static OAuthProblem Unusable => new("invalid_client", "This app's description can't be used.");

    private void Remember(string clientId, OAuthClient client, System.Net.Http.Headers.CacheControlHeaderValue? caching)
    {
        var keep = caching switch
        {
            { NoStore: true } or { NoCache: true } => TimeSpan.Zero,
            { MaxAge: { } maxAge } => maxAge < MaxCacheTime ? maxAge : MaxCacheTime,
            _ => DefaultCacheTime,
        };
        if (keep > TimeSpan.Zero)
        {
            cache.Set(clientId, client, new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = keep, Size = 1 });
        }
    }

    // The whole document, or null if it's larger than any real one.
    private static async Task<byte[]?> ReadAsync(HttpContent content, CancellationToken cancellationToken)
    {
        await using var stream = await content.ReadAsStreamAsync(cancellationToken);
        var buffer = new byte[MaxBytes + 1];
        var length = await stream.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken);
        return length > MaxBytes ? null : buffer[..length];
    }

    // The client the document describes, or null if it isn't one this server can sign in: it must
    // name this very address, have a name and addresses to return to, and need no secret.
    private static OAuthClient? Parse(string clientId, byte[] json)
    {
        Document? document;
        try
        {
            document = JsonSerializer.Deserialize<Document>(json);
        }
        catch (JsonException)
        {
            return null;
        }

        if (document is null || !string.Equals(document.ClientId, clientId, StringComparison.Ordinal) || document.ClientSecret is not null)
        {
            return null;
        }

        // This server's clients have no secret ("none"). The list, when there is one, says what else
        // the client can do besides its preferred method; extra grant types are ignored.
        var canGoWithoutASecret = document.AuthMethods is { } methods
            ? methods.Contains("none", StringComparer.Ordinal)
            : document.AuthMethod is null or "none";
        if (!canGoWithoutASecret
            || document.GrantTypes?.Contains("authorization_code", StringComparer.Ordinal) == false
            || document.ResponseTypes?.Contains("code", StringComparer.Ordinal) == false)
        {
            return null;
        }

        var name = new string([.. (document.Name ?? string.Empty).Where(c => !char.IsControl(c))]).Trim();
        string[] redirects = [.. (document.RedirectUris ?? []).OfType<string>().Where(OAuthRedirects.IsAcceptable)];
        return name.Length == 0 || redirects.Length == 0
            ? null
            : new OAuthClient
            {
                Id = OAuthClientIds.IdOfDocument(clientId),
                Name = name.Length > MaxNameLength ? name[..MaxNameLength] : name,
                RedirectUris = redirects,
            };
    }

    public void Dispose() => cache.Dispose();

    private sealed record Document(
        [property: JsonPropertyName("client_id")] string? ClientId,
        [property: JsonPropertyName("client_name")] string? Name,
        [property: JsonPropertyName("redirect_uris")] string?[]? RedirectUris,
        [property: JsonPropertyName("grant_types")] string[]? GrantTypes,
        [property: JsonPropertyName("response_types")] string[]? ResponseTypes,
        [property: JsonPropertyName("token_endpoint_auth_method")] string? AuthMethod,
        [property: JsonPropertyName("token_endpoint_auth_methods_supported")] string[]? AuthMethods,
        [property: JsonPropertyName("client_secret")] JsonElement? ClientSecret);
}

// The two kinds of client_id: the id a client got by registering, and the address of a client's
// metadata document. Grants keep a Guid for both.
public static class OAuthClientIds
{
    // An https address with a path, without a fragment, a name and password, or "." and ".." parts.
    // Compared as it's written, never tidied up first.
    public static bool IsDocument(string? clientId)
    {
        if (clientId is not { Length: <= 2000 }
            || !clientId.StartsWith("https://", StringComparison.Ordinal)
            || clientId.Contains('#', StringComparison.Ordinal)
            || clientId.Contains('\\', StringComparison.Ordinal)
            || !Uri.TryCreate(clientId, UriKind.Absolute, out var uri)
            || uri.UserInfo.Length > 0)
        {
            return false;
        }

        var parts = clientId["https://".Length..].Split('?')[0].Split('/');
        return parts.Length > 1
            && uri.AbsolutePath != "/"
            && !parts.Skip(1).Any(part => Uri.UnescapeDataString(part) is "." or "..");
    }

    // The Guid a document's address has in grants: made from the address, so it's the same every
    // time and nothing needs storing. Version 8 ("custom"), which registered clients (version 7)
    // never are.
    public static Guid IdOfDocument(string clientId)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(clientId))[..16];
        bytes[6] = (byte)((bytes[6] & 0x0F) | 0x80);
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);
        return new Guid(bytes, bigEndian: true);
    }

    // Whether a client_id a client sends is the one a grant was made for.
    public static bool Matches(string clientId, Guid id)
        => IsDocument(clientId)
            ? IdOfDocument(clientId) == id
            : id.Version != 8 && string.Equals(clientId, id.ToString(), StringComparison.Ordinal);
}
