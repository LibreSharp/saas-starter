using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Alba;
using ApiHost.Features.Account;
using ApiHost.Features.Auth;
using ApiHost.Features.Integrations;
using ApiHost.Features.Todos;
using ApiHost.Identity;
using ApiHost.Integrations;
using ApiHost.Integrations.Mcp;
using ApiHost.Integrations.OAuth;
using ApiHost.Integrations.Webhooks;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Wolverine.Tracking;

namespace ApiHost.Tests;

// --Auth saas only (excluded otherwise by template.json): the authorization server an AI
// assistant signs in through, and /mcp accepting what it issues.
[Collection("api")]
public class OAuthTests(AppFixture fixture)
{
    private const string Password = "P@ssword123!";
    private const string RedirectUri = "https://assistant.example/callback";

    private sealed record Person(string AccessToken, string Email);

    private async Task<Person> SignUpAsync()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        await fixture.RegisterConfirmedUserAsync(email, Password);
        var tokens = (await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new LoginRequest(email, Password)).ToUrl("/api/auth/login");
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<LoginResponse>()!;
        return new Person(tokens.AccessToken, email);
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

    // A client that describes itself at an address, as Claude and ChatGPT do: nothing to register.
    private string Describe(Func<string, object>? document = null)
    {
        var clientId = $"https://assistant.example/{Guid.NewGuid():N}/client.json";
        fixture.ClientDocuments.Publish(clientId, (document ?? Description)(clientId));
        return clientId;
    }

    private static object Description(string clientId)
        => new { client_id = clientId, client_name = "Described assistant", redirect_uris = new[] { RedirectUri }, token_endpoint_auth_method = "none" };

    private Task<IScenarioResult> PromptAsync(Person person, AuthorizationRequest request, HttpStatusCode expected = HttpStatusCode.OK)
        => fixture.Host.Scenario(s =>
        {
            s.Post.Json(request).ToUrl("/api/oauth/authorization-request");
            s.WithBearerToken(person.AccessToken);
            s.StatusCodeShouldBe(expected);
        });

    [Fact]
    public async Task a_client_with_a_metadata_document_connects_without_registering()
    {
        var person = await SignUpAsync();
        var clientId = Describe();
        var (verifier, challenge) = Pkce();

        var prompt = (await PromptAsync(person, RequestFor(clientId, challenge))).ReadAsJson<OAuthEndpoints.AuthorizationPrompt>()!;
        Assert.Equal(("Described assistant", "assistant.example", false), (prompt.ClientName, prompt.ClientHost, prompt.ReturnsToThisComputer));

        var code = await ApproveAsync(person, RequestFor(clientId, challenge));
        Assert.Equal("invalid_grant", (await ExchangeAsync(Describe(), code, verifier)).Body.GetProperty("error").GetString());
        var (status, body) = await ExchangeAsync(clientId, code, verifier);
        Assert.Equal(HttpStatusCode.OK, status);

        await using (var client = await McpClientAsync($"Bearer {body.GetProperty("access_token").GetString()}"))
        {
            Assert.NotEmpty(await client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken));
        }

        // The id the grant keeps for the address isn't a client_id of its own.
        var refresh = body.GetProperty("refresh_token").GetString()!;
        Assert.Equal(HttpStatusCode.BadRequest, (await RefreshAsync(OAuthClientIds.IdOfDocument(clientId).ToString(), refresh)).Status);
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(clientId, refresh)).Status);
    }

    // What these publish, as of December 2026: extra grant types, and for ChatGPT a preferred method
    // this server doesn't have beside one it does.
    [Theory]
    [InlineData("""{"client_id":"ID","client_name":"Claude","redirect_uris":["https://assistant.example/callback"],"grant_types":["authorization_code","refresh_token","urn:ietf:params:oauth:grant-type:jwt-bearer"],"response_types":["code"],"token_endpoint_auth_method":"none"}""")]
    [InlineData("""{"client_id":"ID","client_name":"ChatGPT","redirect_uris":["https://assistant.example/callback"],"token_endpoint_auth_method":"private_key_jwt","token_endpoint_auth_methods_supported":["none","private_key_jwt"],"jwks_uri":"https://assistant.example/jwks.json"}""")]
    public async Task documents_assistants_publish_are_accepted(string document)
    {
        var person = await SignUpAsync();
        var clientId = $"https://assistant.example/{Guid.NewGuid():N}";
        fixture.ClientDocuments.Publish(clientId, document.Replace("ID", clientId, StringComparison.Ordinal));

        await PromptAsync(person, RequestFor(clientId, Pkce().Challenge));
    }

    [Fact]
    public async Task a_document_the_server_cannot_trust_is_refused()
    {
        var person = await SignUpAsync();
        var redirects = new[] { RedirectUri };
        string[] refused =
        [
            // Describes another address; asks for a secret; has no name; nowhere safe to return to.
            Describe(_ => new { client_id = "https://other.example/client.json", client_name = "A", redirect_uris = redirects }),
            Describe(id => new { client_id = id, client_name = "A", redirect_uris = redirects, token_endpoint_auth_method = "client_secret_basic" }),
            Describe(id => new { client_id = id, client_name = "A", redirect_uris = redirects, client_secret = "s3cret" }),
            Describe(id => new { client_id = id, redirect_uris = redirects }),
            Describe(id => new { client_id = id, client_name = "A", redirect_uris = new[] { "http://evil.example/callback" } }),
            // Much too large, not JSON, and not there.
            Describe(id => new { client_id = id, client_name = new string('a', 6000), redirect_uris = redirects }),
            Describe(_ => "just a string"),
            "https://assistant.example/missing.json",
        ];

        foreach (var clientId in refused)
        {
            await PromptAsync(person, RequestFor(clientId, Pkce().Challenge), HttpStatusCode.BadRequest);
        }

        // And a redirect address the document doesn't list.
        await PromptAsync(person, RequestFor(Describe(), Pkce().Challenge) with { RedirectUri = "https://evil.example/callback" }, HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("https://assistant.example/client.json", true)]
    [InlineData("https://assistant.example:8443/oauth/client?v=2", true)]
    [InlineData("http://assistant.example/client.json", false)]
    [InlineData("https://assistant.example", false)]
    [InlineData("https://assistant.example/", false)]
    [InlineData("https://user@assistant.example/client.json", false)]
    [InlineData("https://assistant.example/a/../client.json", false)]
    [InlineData("https://assistant.example/%2E%2E/client.json", false)]
    [InlineData("https://assistant.example/client.json#me", false)]
    public void a_client_id_is_a_document_only_if_it_is_a_plain_https_address(string clientId, bool document)
        => Assert.Equal(document, OAuthClientIds.IsDocument(clientId));

    // The real connection, which the other tests replace with a fake: nothing on the app's own network.
    [Theory]
    [InlineData("https://127.0.0.1/client.json")]
    [InlineData("https://localhost/client.json")]
    [InlineData("https://169.254.169.254/client.json")]
    public async Task a_document_is_never_fetched_from_a_private_address(string url)
    {
        using var client = new HttpClient(PrivateNetworks.PublicOnlyHandler());
        var refused = await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync(new Uri(url), TestContext.Current.CancellationToken));
        Assert.Contains("not a public address", refused.ToString(), StringComparison.Ordinal);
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
        Assert.True(document.GetProperty("client_id_metadata_document_supported").GetBoolean());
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

        // The organisation's log names the app the call came through.
        var call = Assert.Single((await fixture.Host.Scenario(s =>
        {
            s.Get.Url("/api/organisation/ai-activity");
            s.WithBearerToken(person.AccessToken);
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<McpToolCallList>()!.Calls);
        Assert.Equal((McpCallers.App, "Test assistant", "add_todo", person.Email), (call.Via, call.CredentialName, call.Tool, call.Person));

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

    // Whoever took over the account may have connected an assistant: getting the account back ends it.
    [Fact]
    public async Task changing_the_password_ends_the_persons_connections()
    {
        var person = await SignUpAsync();
        var (clientId, access, refresh) = await ConnectAsync(person);

        await fixture.Host.ExecuteAndWaitAsync(() => fixture.Host.Scenario(s =>
        {
            s.Post.Json(new ChangePasswordRequest(Password, "N3w-P@ssword-456!")).ToUrl("/api/account/password");
            s.WithBearerToken(person.AccessToken);
            s.StatusCodeShouldBeOk();
        }));

        await Assert.ThrowsAnyAsync<Exception>(() => McpClientAsync($"Bearer {access}"));
        Assert.Equal(HttpStatusCode.BadRequest, (await RefreshAsync(clientId, refresh)).Status);
    }

    // Even a connection approved with a login that outlived the lock can't get tokens.
    [Fact]
    public async Task a_person_locked_by_an_admin_cannot_refresh()
    {
        var person = await SignUpAsync();
        var (clientId, _, refresh) = await ConnectAsync(person);
        using (var scope = fixture.Host.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = (await users.FindByEmailAsync(person.Email))!;
            await users.SetLockoutEnabledAsync(user, true);
            await users.SetLockoutEndDateAsync(user, Lockout.Indefinitely);
        }

        Assert.Equal(HttpStatusCode.BadRequest, (await RefreshAsync(clientId, refresh)).Status);
    }

    // Expired tokens, approvals never completed, and clients nobody connected are deleted; a working
    // connection isn't touched.
    [Fact]
    public async Task pruning_keeps_working_connections_and_deletes_the_rest()
    {
        var person = await SignUpAsync();
        var (connectedId, access, refresh) = await ConnectAsync(person);
        var unconnectedId = await RegisterAsync();
        var (_, challenge) = Pkce();
        await ApproveAsync(person, RequestFor(unconnectedId, challenge));

        using var scope = fixture.Host.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IOAuthStore>();
        var later = DateTimeOffset.UtcNow.AddHours(2);
        await store.PruneAsync(later, later, TestContext.Current.CancellationToken);
        await store.DeleteUnconnectedClientsAsync(later, TestContext.Current.CancellationToken);

        Assert.Null(await store.FindClientAsync(Guid.Parse(unconnectedId), TestContext.Current.CancellationToken));
        Assert.NotNull(await store.FindClientAsync(Guid.Parse(connectedId), TestContext.Current.CancellationToken));
        Assert.Null(await store.FindTokenByHashAsync(OAuthSecrets.Hash(access), TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(connectedId, refresh)).Status);
    }

    // Options are read per request, so a test can lower a limit for a moment.
    private async Task WithOptionsAsync(Action<OAuthOptions> change, Func<Task> test)
    {
        var options = fixture.Host.Services.GetRequiredService<IOptions<OAuthOptions>>().Value;
        var (unconnected, atCap, perPerson) = (options.MaxUnconnectedClients, options.UnconnectedLifetimeAtCapMinutes, options.MaxConnectionsPerPerson);
        change(options);
        try
        {
            await test();
        }
        finally
        {
            (options.MaxUnconnectedClients, options.UnconnectedLifetimeAtCapMinutes, options.MaxConnectionsPerPerson) = (unconnected, atCap, perPerson);
        }
    }

    // A script that fills the cap with clients nobody connects can't keep a real assistant out.
    [Fact]
    public async Task at_the_cap_clients_nobody_connected_make_way()
        => await WithOptionsAsync(
            options => (options.MaxUnconnectedClients, options.UnconnectedLifetimeAtCapMinutes) = (1, 0),
            async () =>
            {
                var first = await RegisterAsync();
                var second = await RegisterAsync();

                using var scope = fixture.Host.Services.CreateScope();
                var store = scope.ServiceProvider.GetRequiredService<IOAuthStore>();
                Assert.Null(await store.FindClientAsync(Guid.Parse(first), TestContext.Current.CancellationToken));
                Assert.NotNull(await store.FindClientAsync(Guid.Parse(second), TestContext.Current.CancellationToken));
            });

    [Fact]
    public async Task a_person_has_at_most_so_many_connections()
        => await WithOptionsAsync(
            options => options.MaxConnectionsPerPerson = 1,
            async () =>
            {
                var person = await SignUpAsync();
                await ConnectAsync(person);
                var clientId = await RegisterAsync();
                var (_, challenge) = Pkce();

                await fixture.Host.Scenario(s =>
                {
                    s.Post.Json(new OAuthEndpoints.AuthorizeRequest(RequestFor(clientId, challenge), true)).ToUrl("/api/oauth/authorize");
                    s.WithBearerToken(person.AccessToken);
                    s.StatusCodeShouldBe(HttpStatusCode.BadRequest);
                });
            });

    // Sent twice at the same moment, the token is still used twice: whichever request loses, the
    // connection goes.
    [Fact]
    public async Task a_refresh_token_sent_twice_at_once_revokes_the_connection()
    {
        var person = await SignUpAsync();
        var (clientId, _, refresh) = await ConnectAsync(person);

        var results = await Task.WhenAll(RefreshAsync(clientId, refresh), RefreshAsync(clientId, refresh));

        Assert.True(results.Count(r => r.Status == HttpStatusCode.OK) <= 1);
        var connections = (await fixture.Host.Scenario(s =>
        {
            s.Get.Url("/api/oauth/connections");
            s.WithBearerToken(person.AccessToken);
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<List<OAuthEndpoints.Connection>>()!;
        Assert.Empty(connections);
    }

    // With AI assistants turned off, the consent page says so, and approving is refused.
    [Fact]
    public async Task nobody_can_connect_an_app_while_ai_assistants_are_off()
    {
        var person = await SignUpAsync();
        await fixture.Host.Scenario(s =>
        {
            s.Put.Json(new ApiHost.Features.Organisations.AllowAiAssistantsRequest(false)).ToUrl("/api/organisation/ai-assistants");
            s.WithBearerToken(person.AccessToken);
            s.StatusCodeShouldBe(HttpStatusCode.NoContent);
        });
        var clientId = await RegisterAsync();
        var (_, challenge) = Pkce();

        await fixture.Host.Scenario(s =>
        {
            s.Post.Json(RequestFor(clientId, challenge)).ToUrl("/api/oauth/authorization-request");
            s.WithBearerToken(person.AccessToken);
            s.StatusCodeShouldBe(HttpStatusCode.BadRequest);
        });
        await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new OAuthEndpoints.AuthorizeRequest(RequestFor(clientId, challenge), true)).ToUrl("/api/oauth/authorize");
            s.WithBearerToken(person.AccessToken);
            s.StatusCodeShouldBe(HttpStatusCode.BadRequest);
        });
    }
}

