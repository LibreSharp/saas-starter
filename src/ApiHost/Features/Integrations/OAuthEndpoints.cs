using System.Net;
using ApiHost.Billing;
using ApiHost.Identity;
using ApiHost.Integrations;
using ApiHost.Integrations.Mcp;
using ApiHost.Integrations.OAuth;
using ApiHost.Localization;
using ApiHost.Organisations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Wolverine.Http;

namespace ApiHost.Features.Integrations;

// This app's authorization server, which lets an AI assistant or another app act as a person
// without an API key. Modelled on OpenIddict (clients, grants, tokens, scopes; the same endpoint
// paths), so that moving to it later changes nothing for clients. A person signs in and approves
// on a page of the React client (/connect/authorize); everything else is for clients.
//
//   GET  /.well-known/oauth-authorization-server   RFC 8414 metadata
//   POST /connect/register                         RFC 7591 dynamic client registration
//
// A client can instead send the address of its metadata document as client_id and register nothing
// (ClientMetadataDocuments), which the MCP specification now prefers.
//   POST /connect/token                            authorization code + PKCE, and refresh tokens
//   POST /connect/revoke                           RFC 7009
//   POST /api/oauth/authorization-request         what the consent page shows (signed in)
//   POST /api/oauth/authorize                      the person's approval or refusal (signed in)
//   GET  /api/oauth/connections, DELETE .../{id}   Settings: what the person has connected
public static class OAuthEndpoints
{
    [WolverineGet("/.well-known/oauth-authorization-server")]
    public static AuthorizationServerMetadata Metadata(HttpContext http, IConfiguration configuration)
    {
        var origin = ClientUrl.For(configuration, http);
        return new AuthorizationServerMetadata(
            Issuer: origin,
            AuthorizationEndpoint: origin + "/connect/authorize",
            TokenEndpoint: origin + "/connect/token",
            RegistrationEndpoint: origin + "/connect/register",
            RevocationEndpoint: origin + "/connect/revoke",
            ScopesSupported: [.. OAuthScopes.All],
            ResponseTypesSupported: ["code"],
            GrantTypesSupported: ["authorization_code", "refresh_token"],
            CodeChallengeMethodsSupported: ["S256"],
            TokenEndpointAuthMethodsSupported: ["none"],
            IssParameterSupported: true,
            ClientIdMetadataDocumentSupported: true);
    }

    // Anyone can register, as RFC 7591 allows: a client gets no access by it, only the chance to ask a
    // person. Limited per address, capped in all, and its redirect addresses are checked.
    [EnableRateLimiting(AuthRateLimiting.Policy)]
    [WolverinePost("/connect/register")]
    public static async Task<IResult> Register(
        RegisterClientRequest request, IOAuthStore store, IOptions<OAuthOptions> options, TimeProvider clock, CancellationToken cancellationToken)
    {
        var uris = request.RedirectUris ?? [];
        if (uris.Length == 0 || uris.Length > options.Value.MaxRedirectUrisPerClient || uris.Any(uri => !OAuthRedirects.IsAcceptable(uri)))
        {
            return Error("invalid_redirect_uri", "redirect_uris must be https addresses (or http on localhost, or the app's own scheme).");
        }

        // At the cap, clients nobody connected go first: a script that fills it blocks others only briefly.
        if (await store.CountUnconnectedClientsAsync(cancellationToken) >= options.Value.MaxUnconnectedClients)
        {
            await store.DeleteUnconnectedClientsAsync(clock.GetUtcNow().AddMinutes(-options.Value.UnconnectedLifetimeAtCapMinutes), cancellationToken);
        }

        if (await store.CountUnconnectedClientsAsync(cancellationToken) >= options.Value.MaxUnconnectedClients)
        {
            return Results.Json(new TokenError("temporarily_unavailable", "Too many apps are registered."), statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        var name = string.IsNullOrWhiteSpace(request.ClientName) ? "An app" : request.ClientName.Trim();
        var client = new OAuthClient
        {
            Id = Guid.CreateVersion7(),
            Name = name.Length > 200 ? name[..200] : name,
            RedirectUris = uris,
            CreatedAt = clock.GetUtcNow(),
        };
        await store.SaveClientAsync(client, cancellationToken);
        return Results.Json(
            new RegisteredClient(client.Id.ToString(), client.Name, client.RedirectUris, ["authorization_code", "refresh_token"], ["code"], "none", client.CreatedAt.ToUnixTimeSeconds()),
            statusCode: StatusCodes.Status201Created);
    }

    // A client names itself, so what the person can check is where they're sent back to (ReturnsTo),
    // whether that's a program on their own computer, and, for a client with a metadata document,
    // the site that publishes it (ClientHost).
    public record AuthorizationPrompt(string ClientName, string? ClientHost, string ReturnsTo, bool ReturnsToThisComputer, string[] Scopes, Guid OrganisationId, string OrganisationName);

    // For the consent page: what's being asked, validated, so a request with something wrong is
    // shown as a problem and never redirected.
    [Authorize]
    [WolverinePost("/api/oauth/authorization-request")]
    public static async Task<Results<Ok<AuthorizationPrompt>, ProblemHttpResult>> Prompt(
        AuthorizationRequest request,
        System.Security.Claims.ClaimsPrincipal user,
        HttpContext http,
        IConfiguration configuration,
        IOAuthStore store,
        ClientMetadataDocuments documents,
        IOrganisationStore organisations,
        Entitlements entitlements,
        CancellationToken cancellationToken)
    {
        var (valid, problem) = await OAuthRequests.ValidateAsync(request, store, documents, OAuthRequests.ResourceOf(configuration, http), cancellationToken);
        if (valid is null)
        {
            return Problem(problem!);
        }

        if (!await AiAssistantAccess.AllowedAsync(user.GetOrganisationId(), entitlements, organisations, cancellationToken))
        {
            return Problem(new OAuthProblem("access_denied", AiAssistantAccess.TurnedOff));
        }

        var organisation = await organisations.FindAsync(user.GetOrganisationId(), cancellationToken);
        var redirect = new Uri(valid.RedirectUri);
        return TypedResults.Ok(new AuthorizationPrompt(
            valid.Client.Name,
            valid.ClientHost,
            redirect.GetLeftPart(UriPartial.Authority) is { Length: > 0 } authority ? authority : valid.RedirectUri,
            OAuthRedirects.IsLoopback(redirect),
            [.. valid.Scope.Split(' ')],
            user.GetOrganisationId(),
            organisation?.Name ?? string.Empty));
    }

    public record AuthorizeRequest(AuthorizationRequest Request, bool Approve);

    public record AuthorizeResponse(string RedirectUrl);

    // The person's answer. The client's redirect address gets a one-time code (or an error), the
    // state it sent, and this server's address (RFC 9207), so it can tell which server answered.
    [Authorize]
    [WolverinePost("/api/oauth/authorize")]
    public static async Task<Results<Ok<AuthorizeResponse>, ProblemHttpResult>> Authorize(
        AuthorizeRequest body,
        System.Security.Claims.ClaimsPrincipal user,
        HttpContext http,
        IConfiguration configuration,
        IOAuthStore store,
        ClientMetadataDocuments documents,
        IOptions<OAuthOptions> options,
        IOrganisationStore organisations,
        Entitlements entitlements,
        UserManager<ApplicationUser> users,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var (valid, problem) = await OAuthRequests.ValidateAsync(body.Request, store, documents, OAuthRequests.ResourceOf(configuration, http), cancellationToken);
        if (valid is null)
        {
            return Problem(problem!);
        }

        var issuer = ClientUrl.For(configuration, http);
        if (!body.Approve)
        {
            return TypedResults.Ok(new AuthorizeResponse(Redirect(valid, issuer, ("error", "access_denied"))));
        }

        // Only for an organisation they can work in now (a member, and not suspended), and not with
        // a login that outlived an admin's lock.
        var organisationId = user.GetOrganisationId();
        if (!await organisations.CanWorkInAsync(organisationId, user.GetUserId(), user.HasTwoFactor(), cancellationToken)
            || await IsLockedByAdminAsync(users, user.GetUserId()))
        {
            return Problem(new OAuthProblem("access_denied", "You can't work in this organisation."));
        }

        if (!await AiAssistantAccess.AllowedAsync(organisationId, entitlements, organisations, cancellationToken))
        {
            return Problem(new OAuthProblem("access_denied", AiAssistantAccess.TurnedOff));
        }

        if ((await store.ActiveGrantsOfUserAsync(user.GetUserId(), cancellationToken)).Count >= options.Value.MaxConnectionsPerPerson)
        {
            return Problem(new OAuthProblem("access_denied", "You have too many connected apps. Disconnect one in Settings first."));
        }

        var now = clock.GetUtcNow();
        var grant = new OAuthGrant
        {
            Id = Guid.CreateVersion7(),
            ClientId = valid.Client.Id,
            ClientName = valid.Client.Name,
            UserId = user.GetUserId(),
            OrganisationId = organisationId,
            Scope = valid.Scope,
            CreatedAt = now,
        };
        var code = OAuthSecrets.Create(OAuthSecrets.CodePrefix);
        await store.SaveGrantWithCodeAsync(grant, new OAuthToken
        {
            Id = Guid.CreateVersion7(),
            GrantId = grant.Id,
            Kind = OAuthTokenKinds.Code,
            Hash = OAuthSecrets.Hash(code),
            CreatedAt = now,
            ExpiresAt = now.AddSeconds(options.Value.CodeLifetimeSeconds),
            CodeChallenge = valid.CodeChallenge,
            RedirectUri = valid.RedirectUri,
        }, cancellationToken);
        return TypedResults.Ok(new AuthorizeResponse(Redirect(valid, issuer, ("code", code))));
    }

    // Both kinds of grant: trading a code for tokens, and refreshing.
    [WolverinePost("/connect/token")]
    public static async Task<IResult> Token(
        HttpContext http, IConfiguration configuration, IOAuthStore store, IOrganisationStore organisations,
        UserManager<ApplicationUser> users, IOptions<OAuthOptions> options, TimeProvider clock, CancellationToken cancellationToken)
    {
        if (!http.Request.HasFormContentType)
        {
            return Error("invalid_request", "Send the request as application/x-www-form-urlencoded.");
        }

        var form = await http.Request.ReadFormAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var grantType = form["grant_type"].ToString();
        if (grantType is not ("authorization_code" or "refresh_token"))
        {
            return Error("unsupported_grant_type", "grant_type must be authorization_code or refresh_token.");
        }

        var presented = form[grantType == "refresh_token" ? "refresh_token" : "code"].ToString();
        var token = presented.Length == 0 ? null : await store.FindTokenByHashAsync(OAuthSecrets.Hash(presented), cancellationToken);
        var expectedKind = grantType == "refresh_token" ? OAuthTokenKinds.Refresh : OAuthTokenKinds.Code;
        var grant = token is null || token.Kind != expectedKind ? null : await store.FindGrantAsync(token.GrantId, cancellationToken);
        if (token is null || grant is not { RevokedAt: null } || token.ExpiresAt <= now)
        {
            return Error("invalid_grant", "The code or refresh token is unknown, expired or revoked.");
        }

        // A code or refresh token used twice was copied: the whole connection goes.
        if (token.UsedAt is not null)
        {
            await store.RevokeGrantAsync(grant.Id, now, cancellationToken);
            return Error("invalid_grant", "That code or refresh token was already used; the connection was revoked.");
        }

        if (CodeProblem(form, grantType, token, grant, OAuthRequests.ResourceOf(configuration, http)) is { } problem)
        {
            return Error(problem.Error, problem.Description);
        }

        if (!await organisations.CanWorkInAsync(grant.OrganisationId, grant.UserId, hasTwoFactor: true, cancellationToken)
            || await IsLockedByAdminAsync(users, grant.UserId))
        {
            return Error("invalid_grant", "The person who approved this can no longer work in the organisation.");
        }

        // Of two requests at the same moment with the same code, only one gets tokens. The other is
        // the same token used twice, so the connection goes, as above.
        if (!await store.TryUseAsync(token.Id, now, cancellationToken))
        {
            await store.RevokeGrantAsync(grant.Id, now, cancellationToken);
            return Error("invalid_grant", "That code or refresh token was already used; the connection was revoked.");
        }

        var response = await IssueAsync(grant, store, options.Value, now, cancellationToken);
        http.Response.Headers.CacheControl = "no-store";
        http.Response.Headers.Pragma = "no-cache";
        return Results.Json(response);
    }

    // What a client must prove beyond having the token: its own id, and for a code the redirect
    // address and the PKCE verifier of the authorization request, and the resource.
    private static OAuthProblem? CodeProblem(IFormCollection form, string grantType, OAuthToken token, OAuthGrant grant, string resource)
    {
        if (!OAuthClientIds.Matches(form["client_id"].ToString(), grant.ClientId))
        {
            return new OAuthProblem("invalid_grant", "The code or refresh token was issued to another app.");
        }

        if (grantType != "authorization_code")
        {
            return null;
        }

        if (!string.Equals(form["redirect_uri"].ToString(), token.RedirectUri, StringComparison.Ordinal)
            || !OAuthSecrets.PkceMatches(form["code_verifier"].ToString(), token.CodeChallenge ?? string.Empty))
        {
            return new OAuthProblem("invalid_grant", "The redirect_uri or code_verifier doesn't match the authorization request.");
        }

        var requested = form["resource"].ToString();
        return requested.Length > 0 && !string.Equals(requested.TrimEnd('/'), resource, StringComparison.Ordinal)
            ? new OAuthProblem("invalid_target", "Tokens from here are only for this app's MCP endpoint.")
            : null;
    }

    // A new access token and refresh token; the old refresh token is used up (rotation).
    private static async Task<TokenResponse> IssueAsync(OAuthGrant grant, IOAuthStore store, OAuthOptions options, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (grant.ActivatedAt is null)
        {
            grant.ActivatedAt = now;
            await store.SaveGrantAsync(grant, cancellationToken);
        }

        var access = OAuthSecrets.Create(OAuthSecrets.AccessPrefix);
        var refresh = OAuthSecrets.Create(OAuthSecrets.RefreshPrefix);
        var lifetime = TimeSpan.FromMinutes(options.AccessTokenLifetimeMinutes);
        await store.SaveTokensAsync(
        [
            new OAuthToken { Id = Guid.CreateVersion7(), GrantId = grant.Id, Kind = OAuthTokenKinds.Access, Hash = OAuthSecrets.Hash(access), CreatedAt = now, ExpiresAt = now + lifetime },
            new OAuthToken { Id = Guid.CreateVersion7(), GrantId = grant.Id, Kind = OAuthTokenKinds.Refresh, Hash = OAuthSecrets.Hash(refresh), CreatedAt = now, ExpiresAt = now.AddDays(options.RefreshTokenLifetimeDays) },
        ], cancellationToken);
        return new TokenResponse(access, "Bearer", (int)lifetime.TotalSeconds, refresh, grant.Scope);
    }

    // RFC 7009: revoking either token of a connection ends the connection. Always 200, so it
    // tells nobody whether a token existed.
    [WolverinePost("/connect/revoke")]
    public static async Task<IResult> Revoke(HttpContext http, IOAuthStore store, TimeProvider clock, CancellationToken cancellationToken)
    {
        if (http.Request.HasFormContentType)
        {
            var form = await http.Request.ReadFormAsync(cancellationToken);
            var presented = form["token"].ToString();
            var token = presented.Length == 0 ? null : await store.FindTokenByHashAsync(OAuthSecrets.Hash(presented), cancellationToken);
            if (token is not null && await store.FindGrantAsync(token.GrantId, cancellationToken) is { } grant
                && OAuthClientIds.Matches(form["client_id"].ToString(), grant.ClientId))
            {
                await store.RevokeGrantAsync(grant.Id, clock.GetUtcNow(), cancellationToken);
            }
        }

        return Results.Ok();
    }

    public record Connection(Guid Id, string ClientName, string[] Scopes, Guid OrganisationId, DateTimeOffset CreatedAt, DateTimeOffset? LastUsedAt);

    [Authorize]
    [WolverineGet("/api/oauth/connections")]
    public static async Task<IReadOnlyList<Connection>> Connections(System.Security.Claims.ClaimsPrincipal user, IOAuthStore store, CancellationToken cancellationToken)
        => [.. (await store.ActiveGrantsOfUserAsync(user.GetUserId(), cancellationToken))
            .Select(g => new Connection(g.Id, g.ClientName, [.. g.Scopes], g.OrganisationId, g.CreatedAt, g.LastUsedAt))];

    [Authorize]
    [WolverineDelete("/api/oauth/connections/{id}")]
    public static async Task<Results<NoContent, NotFound>> Disconnect(
        Guid id, System.Security.Claims.ClaimsPrincipal user, IOAuthStore store, TimeProvider clock, CancellationToken cancellationToken)
    {
        if (await store.FindGrantAsync(id, cancellationToken) is not { } grant || grant.UserId != user.GetUserId())
        {
            return TypedResults.NotFound();
        }

        await store.RevokeGrantAsync(grant.Id, clock.GetUtcNow(), cancellationToken);
        return TypedResults.NoContent();
    }

    private static string Redirect(ValidAuthorization valid, string issuer, (string Name, string Value) result)
    {
        var query = new List<string> { $"{result.Name}={WebUtility.UrlEncode(result.Value)}" };
        if (valid.State is not null)
        {
            query.Add($"state={WebUtility.UrlEncode(valid.State)}");
        }

        query.Add($"iss={WebUtility.UrlEncode(issuer)}");
        return valid.RedirectUri + (valid.RedirectUri.Contains('?', StringComparison.Ordinal) ? "&" : "?") + string.Join('&', query);
    }

    // An admin's lock, not a lockout from failed logins: someone guessing the password mustn't be
    // able to cut off the person's assistant.
    private static async Task<bool> IsLockedByAdminAsync(UserManager<ApplicationUser> users, string userId)
        => await users.FindByIdAsync(userId) is not { } account || account.IsLockedByAdmin();

    private static IResult Error(string error, string description)
        => Results.Json(new TokenError(error, description), statusCode: StatusCodes.Status400BadRequest);

    private static ProblemHttpResult Problem(OAuthProblem problem)
        => TypedResults.Problem(title: Texts.T(problem.Description), statusCode: StatusCodes.Status400BadRequest);
}
