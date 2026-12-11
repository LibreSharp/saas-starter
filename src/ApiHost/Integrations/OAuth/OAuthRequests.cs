using System.Text.Json.Serialization;
using ApiHost.Identity;
using ApiHost.Integrations.Mcp;

namespace ApiHost.Integrations.OAuth;

// What a client sends to the authorization endpoint (RFC 6749 section 4.1.1 with PKCE, RFC 7636),
// as the consent page forwards it.
public record AuthorizationRequest(
    string? ClientId,
    string? RedirectUri,
    string? ResponseType,
    string? CodeChallenge,
    string? CodeChallengeMethod,
    string? Scope,
    string? Resource,
    string? State);

// A request that passed OAuthRequests.Validate. ClientHost is the site that describes the client,
// for one with a metadata document, and null for one that registered itself.
public record ValidAuthorization(OAuthClient Client, string? ClientHost, string RedirectUri, string CodeChallenge, string Scope, string? State);

// What's wrong with a request: the OAuth error code and a sentence for the person.
public record OAuthProblem(string Error, string Description);

public static class OAuthRequests
{
    // The address of this app's own MCP endpoint, which tokens are for (RFC 8707).
    public static string ResourceOf(IConfiguration configuration, HttpContext context)
        => ClientUrl.For(configuration, context) + McpResource.Path;

    // Checks the request against what the client registered or describes. Never sends anyone to a
    // redirect address that isn't exactly one of the client's, so a bad request is answered here, not
    // by redirecting.
    public static async Task<(ValidAuthorization? Valid, OAuthProblem? Problem)> ValidateAsync(
        AuthorizationRequest request, IOAuthStore store, ClientMetadataDocuments documents, string resource, CancellationToken cancellationToken)
    {
        var (client, unknown) = await FindClientAsync(request.ClientId, store, documents, resource, cancellationToken);
        if (client is null)
        {
            return (null, unknown);
        }

        if (string.IsNullOrEmpty(request.RedirectUri) || !client.RedirectUris.Any(registered => OAuthRedirects.Matches(registered, request.RedirectUri)))
        {
            return (null, new OAuthProblem("invalid_request", "The address to return to isn't one this app registered."));
        }

        if (!string.Equals(request.ResponseType, "code", StringComparison.Ordinal))
        {
            return (null, new OAuthProblem("unsupported_response_type", "Only the authorization code is supported."));
        }

        // Required, and S256 only (OAuth 2.1): no plain method.
        if (string.IsNullOrEmpty(request.CodeChallenge) || !string.Equals(request.CodeChallengeMethod, "S256", StringComparison.Ordinal)
            || request.CodeChallenge.Length is < 43 or > 128)
        {
            return (null, new OAuthProblem("invalid_request", "The request has no PKCE code challenge (S256)."));
        }

        if (request.Resource is not null && !string.Equals(request.Resource.TrimEnd('/'), resource, StringComparison.Ordinal))
        {
            return (null, new OAuthProblem("invalid_target", "Tokens from here are only for this app's MCP endpoint."));
        }

        if (OAuthScopes.Normalise(request.Scope) is not { } scope)
        {
            return (null, new OAuthProblem("invalid_scope", "The request asks for access this app doesn't have."));
        }

        var host = OAuthClientIds.IsDocument(request.ClientId) ? new Uri(request.ClientId!).Authority : null;
        return (new ValidAuthorization(client, host, request.RedirectUri, request.CodeChallenge, scope, request.State), null);
    }

    // The client behind a client_id: the one described at that address, or one that registered.
    private static async Task<(OAuthClient? Client, OAuthProblem? Problem)> FindClientAsync(
        string? clientId, IOAuthStore store, ClientMetadataDocuments documents, string resource, CancellationToken cancellationToken)
    {
        // Never this app's own address.
        if (OAuthClientIds.IsDocument(clientId) && !string.Equals(new Uri(clientId!).Authority, new Uri(resource).Authority, StringComparison.OrdinalIgnoreCase))
        {
            return await documents.FindAsync(clientId!, cancellationToken);
        }

        return Guid.TryParse(clientId, out var id) && await store.FindClientAsync(id, cancellationToken) is { } client
            ? (client, null)
            : (null, new OAuthProblem("invalid_request", "This app isn't registered."));
    }
}

public static class OAuthRedirects
{
    // https, an http address on the loopback interface (for apps on the person's own computer),
    // or an app's own scheme (myapp://callback). Never a page's script, and never with a fragment.
    public static bool IsAcceptable(string value)
    {
        if (value.Length > 2000 || !Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Fragment.Length > 0 || uri.UserInfo.Length > 0)
        {
            return false;
        }

        if (uri.Scheme == Uri.UriSchemeHttps)
        {
            return true;
        }

        if (uri.Scheme == Uri.UriSchemeHttp)
        {
            return IsLoopback(uri);
        }

        // Another app's own scheme, as long as it is not one the web uses for something else.
        return uri.Scheme is not ("javascript" or "data" or "file" or "vbscript" or "blob" or "ftp" or "ws" or "wss")
            && uri.Scheme.Length >= 3;
    }

    // Exactly the registered address; on the loopback interface any port (RFC 8252 section 7.3).
    public static bool Matches(string registered, string requested)
    {
        if (string.Equals(registered, requested, StringComparison.Ordinal))
        {
            return true;
        }

        return Uri.TryCreate(registered, UriKind.Absolute, out var a) && Uri.TryCreate(requested, UriKind.Absolute, out var b)
            && a.Scheme == Uri.UriSchemeHttp && b.Scheme == Uri.UriSchemeHttp && IsLoopback(a) && IsLoopback(b)
            && a.Host == b.Host && a.PathAndQuery == b.PathAndQuery;
    }

    public static bool IsLoopback(Uri uri) => uri.Host is "localhost" or "127.0.0.1" or "[::1]";
}

public record RegisterClientRequest(
    [property: JsonPropertyName("client_name")] string? ClientName,
    [property: JsonPropertyName("redirect_uris")] string[]? RedirectUris);

// RFC 7591: what a client is told about itself.
public record RegisteredClient(
    [property: JsonPropertyName("client_id")] string ClientId,
    [property: JsonPropertyName("client_name")] string ClientName,
    [property: JsonPropertyName("redirect_uris")] string[] RedirectUris,
    [property: JsonPropertyName("grant_types")] string[] GrantTypes,
    [property: JsonPropertyName("response_types")] string[] ResponseTypes,
    [property: JsonPropertyName("token_endpoint_auth_method")] string TokenEndpointAuthMethod,
    [property: JsonPropertyName("client_id_issued_at")] long ClientIdIssuedAt);

public record TokenResponse(
    [property: JsonPropertyName("access_token")] string AccessToken,
    [property: JsonPropertyName("token_type")] string TokenType,
    [property: JsonPropertyName("expires_in")] int ExpiresIn,
    [property: JsonPropertyName("refresh_token")] string RefreshToken,
    [property: JsonPropertyName("scope")] string Scope);

public record TokenError(
    [property: JsonPropertyName("error")] string Error,
    [property: JsonPropertyName("error_description")] string ErrorDescription);

// RFC 8414: how a client finds this authorization server's endpoints.
public record AuthorizationServerMetadata(
    [property: JsonPropertyName("issuer")] string Issuer,
    [property: JsonPropertyName("authorization_endpoint")] string AuthorizationEndpoint,
    [property: JsonPropertyName("token_endpoint")] string TokenEndpoint,
    [property: JsonPropertyName("registration_endpoint")] string RegistrationEndpoint,
    [property: JsonPropertyName("revocation_endpoint")] string RevocationEndpoint,
    [property: JsonPropertyName("scopes_supported")] string[] ScopesSupported,
    [property: JsonPropertyName("response_types_supported")] string[] ResponseTypesSupported,
    [property: JsonPropertyName("grant_types_supported")] string[] GrantTypesSupported,
    [property: JsonPropertyName("code_challenge_methods_supported")] string[] CodeChallengeMethodsSupported,
    [property: JsonPropertyName("token_endpoint_auth_methods_supported")] string[] TokenEndpointAuthMethodsSupported,
    [property: JsonPropertyName("authorization_response_iss_parameter_supported")] bool IssParameterSupported,
    [property: JsonPropertyName("client_id_metadata_document_supported")] bool ClientIdMetadataDocumentSupported);
