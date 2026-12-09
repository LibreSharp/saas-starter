using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Alba;
using ApiHost.Features.Auth;
using ApiHost.Features.Integrations;
using ApiHost.Features.Todos;
using ApiHost.Identity;
using ApiHost.Integrations;
using ApiHost.Integrations.OAuth;
using Microsoft.IdentityModel.JsonWebTokens;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace ApiHost.Tests;

// --Auth saas only (excluded otherwise by template.json): the authorization server an AI
// assistant signs in through, and /mcp accepting what it issues.
[Collection("api")]
public class OAuthTests(AppFixture fixture)
{
    private const string Password = "P@ssword123!";
    private const string RedirectUri = "https://assistant.example/callback";

    private sealed record Person(string AccessToken);

    private async Task<Person> SignUpAsync()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        await fixture.RegisterConfirmedUserAsync(email, Password);
        var tokens = (await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new LoginRequest(email, Password)).ToUrl("/api/auth/login");
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<LoginResponse>()!;
        return new Person(tokens.AccessToken);
    }

    // The client registers itself, as an AI assistant does when a connector is added.
    private async Task<string> RegisterAsync(string redirectUri = RedirectUri)
    {
        var registered = (await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new { client_name = "Test assistant", redirect_uris = new[] { redirectUri } }).ToUrl("/connect/register");
            s.StatusCodeShouldBe(HttpStatusCode.Created);
        })).ReadAsJson<JsonElement>();
        return registered.GetProperty("client_id").GetString()!;
    }

    private static (string Verifier, string Challenge) Pkce()
    {
        var verifier = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var challenge = Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return (verifier, challenge);
    }

    private AuthorizationRequest RequestFor(string clientId, string challenge, string? scope = "mcp:read mcp:write", string? resource = null)
        => new(clientId, RedirectUri, "code", challenge, "S256", scope, resource, "state-123");

    // The person approves on the consent page: returns the code the client's redirect address gets.
    private async Task<string> ApproveAsync(Person person, AuthorizationRequest request)
    {
        var response = (await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new OAuthEndpoints.AuthorizeRequest(request, true)).ToUrl("/api/oauth/authorize");
            s.WithBearerToken(person.AccessToken);
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<OAuthEndpoints.AuthorizeResponse>()!;
        var redirect = new Uri(response.RedirectUrl);
        Assert.StartsWith(RedirectUri, response.RedirectUrl, StringComparison.Ordinal);
        var query = System.Web.HttpUtility.ParseQueryString(redirect.Query);
        Assert.Equal("state-123", query["state"]);
        Assert.NotNull(query["iss"]);
        return query["code"]!;
    }

    private async Task<(HttpStatusCode Status, JsonElement Body)> TokenAsync(params (string Name, string Value)[] fields)
    {
        var result = await fixture.Host.Scenario(s =>
        {
            s.Post.FormData(fields.ToDictionary(f => f.Name, f => f.Value, StringComparer.Ordinal)).ToUrl("/connect/token");
            s.IgnoreStatusCode();
        });
        return ((HttpStatusCode)result.Context.Response.StatusCode, result.ReadAsJson<JsonElement>());
    }

    private Task<(HttpStatusCode Status, JsonElement Body)> ExchangeAsync(string clientId, string code, string verifier, string redirectUri = RedirectUri)
        => TokenAsync(("grant_type", "authorization_code"), ("code", code), ("client_id", clientId), ("redirect_uri", redirectUri), ("code_verifier", verifier));

    private Task<(HttpStatusCode Status, JsonElement Body)> RefreshAsync(string clientId, string refreshToken)
        => TokenAsync(("grant_type", "refresh_token"), ("refresh_token", refreshToken), ("client_id", clientId));

    private async Task<(string ClientId, string Access, string Refresh)> ConnectAsync(Person person, string scope = "mcp:read mcp:write")
    {
        var clientId = await RegisterAsync();
        var (verifier, challenge) = Pkce();
        var code = await ApproveAsync(person, RequestFor(clientId, challenge, scope));
        var (status, body) = await ExchangeAsync(clientId, code, verifier);
        Assert.Equal(HttpStatusCode.OK, status);
        return (clientId, body.GetProperty("access_token").GetString()!, body.GetProperty("refresh_token").GetString()!);
    }

    private async Task<McpClient> McpClientAsync(string authorization)
    {
        var http = fixture.Host.Server.CreateClient();
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(http.BaseAddress!, IntegrationsSetup.McpPath),
                AdditionalHeaders = new Dictionary<string, string>(StringComparer.Ordinal) { ["Authorization"] = authorization },
            },
            http,
            ownsHttpClient: true);
        return await McpClient.CreateAsync(transport);
    }

    [Fact]
    public async Task the_server_describes_itself()
    {
        var document = (await fixture.Host.Scenario(s =>
        {
            s.Get.Url("/.well-known/oauth-authorization-server");
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<JsonElement>();
        Assert.EndsWith("/connect/token", document.GetProperty("token_endpoint").GetString(), StringComparison.Ordinal);
        Assert.EndsWith("/connect/register", document.GetProperty("registration_endpoint").GetString(), StringComparison.Ordinal);
        Assert.Equal("S256", Assert.Single(document.GetProperty("code_challenge_methods_supported").EnumerateArray()).GetString());
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("http://evil.example/callback")]
    [InlineData("https://assistant.example/callback#fragment")]
    [InlineData("not a uri")]
    public async Task a_client_cannot_register_an_unsafe_redirect_address(string redirectUri)
        => await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new { client_name = "Bad", redirect_uris = new[] { redirectUri } }).ToUrl("/connect/register");
            s.StatusCodeShouldBe(HttpStatusCode.BadRequest);
        });

    [Fact]
    public async Task a_person_approves_and_the_assistant_uses_mcp_until_the_connection_is_revoked()
    {
        var person = await SignUpAsync();
        var (clientId, access, refresh) = await ConnectAsync(person);

        await using (var client = await McpClientAsync($"Bearer {access}"))
        {
            var added = await client.CallToolAsync("add_todo", new Dictionary<string, object?>(StringComparer.Ordinal) { ["title"] = "From an assistant" }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.NotEqual(true, added.IsError);
        }

        // Settings lists the connection.
        var connections = (await fixture.Host.Scenario(s =>
        {
            s.Get.Url("/api/oauth/connections");
            s.WithBearerToken(person.AccessToken);
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<List<OAuthEndpoints.Connection>>()!;
        var connection = Assert.Single(connections);
        Assert.Equal("Test assistant", connection.ClientName);

        await fixture.Host.Scenario(s =>
        {
            s.Delete.Url($"/api/oauth/connections/{connection.Id}");
            s.WithBearerToken(person.AccessToken);
            s.StatusCodeShouldBe(HttpStatusCode.NoContent);
        });

        // Revoked at once: the access token, and the refresh token.
        await Assert.ThrowsAnyAsync<Exception>(() => McpClientAsync($"Bearer {access}"));
        Assert.Equal(HttpStatusCode.BadRequest, (await RefreshAsync(clientId, refresh)).Status);
    }

    [Fact]
    public async Task a_read_connection_cannot_change_anything()
    {
        var person = await SignUpAsync();
        var (_, access, _) = await ConnectAsync(person, "mcp:read");

        await using var client = await McpClientAsync($"Bearer {access}");
        var added = await client.CallToolAsync("add_todo", new Dictionary<string, object?>(StringComparer.Ordinal) { ["title"] = "Nope" }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(true, added.IsError);
    }

    [Fact]
    public async Task a_users_own_login_is_still_refused_at_mcp()
    {
        var person = await SignUpAsync();
        await Assert.ThrowsAnyAsync<Exception>(() => McpClientAsync($"Bearer {person.AccessToken}"));
    }

    [Fact]
    public async Task a_refresh_token_works_once_and_using_it_again_revokes_the_connection()
    {
        var person = await SignUpAsync();
        var (clientId, _, refresh) = await ConnectAsync(person);

        var (status, body) = await RefreshAsync(clientId, refresh);
        Assert.Equal(HttpStatusCode.OK, status);
        var newAccess = body.GetProperty("access_token").GetString()!;
        var newRefresh = body.GetProperty("refresh_token").GetString()!;
        Assert.NotEqual(refresh, newRefresh, StringComparer.Ordinal);
        await using (await McpClientAsync($"Bearer {newAccess}"))
        {
        }

        // The old one again: copied. Everything of the connection stops working.
        Assert.Equal(HttpStatusCode.BadRequest, (await RefreshAsync(clientId, refresh)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await RefreshAsync(clientId, newRefresh)).Status);
        await Assert.ThrowsAnyAsync<Exception>(() => McpClientAsync($"Bearer {newAccess}"));
    }

    [Fact]
    public async Task a_code_is_checked_against_the_request_and_works_once()
    {
        var person = await SignUpAsync();
        var clientId = await RegisterAsync();
        var (verifier, challenge) = Pkce();

        // The wrong verifier, and the wrong redirect address, don't get tokens (and don't use the code up).
        var code = await ApproveAsync(person, RequestFor(clientId, challenge));
        Assert.Equal("invalid_grant", (await ExchangeAsync(clientId, code, Pkce().Verifier)).Body.GetProperty("error").GetString());
        Assert.Equal("invalid_grant", (await ExchangeAsync(clientId, code, verifier, "https://assistant.example/other")).Body.GetProperty("error").GetString());

        Assert.Equal(HttpStatusCode.OK, (await ExchangeAsync(clientId, code, verifier)).Status);
        Assert.Equal("invalid_grant", (await ExchangeAsync(clientId, code, verifier)).Body.GetProperty("error").GetString());
    }

    [Fact]
    public async Task a_code_is_for_the_client_it_was_issued_to()
    {
        var person = await SignUpAsync();
        var clientId = await RegisterAsync();
        var other = await RegisterAsync();
        var (verifier, challenge) = Pkce();
        var code = await ApproveAsync(person, RequestFor(clientId, challenge));

        Assert.Equal("invalid_grant", (await ExchangeAsync(other, code, verifier)).Body.GetProperty("error").GetString());
    }

    [Fact]
    public async Task a_bad_authorization_request_is_refused_not_redirected()
    {
        var person = await SignUpAsync();
        var clientId = await RegisterAsync();
        var challenge = Pkce().Challenge;

        foreach (var request in new[]
        {
            RequestFor(clientId, challenge) with { RedirectUri = "https://evil.example/callback" },
            RequestFor(clientId, challenge) with { CodeChallengeMethod = "plain" },
            RequestFor(clientId, challenge) with { CodeChallenge = null },
            RequestFor(clientId, challenge) with { ResponseType = "token" },
            RequestFor(clientId, challenge, scope: "admin"),
            RequestFor(clientId, challenge, resource: "https://other.example/mcp"),
            RequestFor(Guid.NewGuid().ToString(), challenge),
        })
        {
            await fixture.Host.Scenario(s =>
            {
                s.Post.Json(new OAuthEndpoints.AuthorizeRequest(request, true)).ToUrl("/api/oauth/authorize");
                s.WithBearerToken(person.AccessToken);
                s.StatusCodeShouldBe(HttpStatusCode.BadRequest);
            });
        }
    }

    [Fact]
    public async Task the_consent_page_is_told_the_app_and_where_the_person_returns_to()
    {
        var person = await SignUpAsync();
        var clientId = await RegisterAsync();
        var prompt = (await fixture.Host.Scenario(s =>
        {
            s.Post.Json(RequestFor(clientId, Pkce().Challenge, "mcp:read")).ToUrl("/api/oauth/authorization-request");
            s.WithBearerToken(person.AccessToken);
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<OAuthEndpoints.AuthorizationPrompt>()!;
        Assert.Equal("Test assistant", prompt.ClientName);
        Assert.Equal("https://assistant.example", prompt.ReturnsTo);
        Assert.Equal(["mcp:read"], prompt.Scopes);
    }

    [Fact]
    public async Task refusing_sends_the_client_an_error()
    {
        var person = await SignUpAsync();
        var clientId = await RegisterAsync();
        var response = (await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new OAuthEndpoints.AuthorizeRequest(RequestFor(clientId, Pkce().Challenge), false)).ToUrl("/api/oauth/authorize");
            s.WithBearerToken(person.AccessToken);
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<OAuthEndpoints.AuthorizeResponse>()!;
        Assert.Contains("error=access_denied", response.RedirectUrl, StringComparison.Ordinal);
        Assert.DoesNotContain("code=", response.RedirectUrl, StringComparison.Ordinal);
    }

    [Fact]
    public async Task approving_needs_a_signed_in_person()
        => await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new OAuthEndpoints.AuthorizeRequest(RequestFor(Guid.NewGuid().ToString(), "x"), true)).ToUrl("/api/oauth/authorize");
            s.StatusCodeShouldBe(HttpStatusCode.Unauthorized);
        });

    [Fact]
    public async Task revoking_a_token_ends_the_connection()
    {
        var person = await SignUpAsync();
        var (clientId, access, refresh) = await ConnectAsync(person);

        await fixture.Host.Scenario(s =>
        {
            s.Post.FormData(new Dictionary<string, string>(StringComparer.Ordinal) { ["token"] = refresh, ["client_id"] = clientId }).ToUrl("/connect/revoke");
            s.StatusCodeShouldBeOk();
        });

        await Assert.ThrowsAnyAsync<Exception>(() => McpClientAsync($"Bearer {access}"));
    }
}
