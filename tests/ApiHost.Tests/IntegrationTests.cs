using System.Net;
using System.Text.Json;
using Alba;
using ApiHost.Billing;
using ApiHost.Features.Auth;
using ApiHost.Features.Integrations;
using ApiHost.Features.Organisations;
using ApiHost.Features.Todos;
using ApiHost.Identity;
using ApiHost.Integrations;
using ApiHost.Integrations.ApiKeys;
using ApiHost.Integrations.Mcp;
using ApiHost.Organisations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Wolverine.Tracking;

namespace ApiHost.Tests;

// --Auth saas only (excluded otherwise by template.json): API keys and the MCP endpoint.
[Collection("api")]
public class IntegrationTests(AppFixture fixture)
{
    private const string Password = "P@ssword123!";

    private sealed record Session(string UserId, LoginResponse Tokens)
    {
        public string AccessToken => Tokens.AccessToken;

        public Guid OrganisationId => Guid.Parse(new JsonWebToken(AccessToken).GetClaim(OrganisationClaims.OrganisationId).Value);
    }

    private async Task<Session> SignUpAsync()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        await fixture.RegisterConfirmedUserAsync(email, Password);
        var tokens = (await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new LoginRequest(email, Password)).ToUrl("/api/auth/login");
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<LoginResponse>()!;
        return new Session(new JsonWebToken(tokens.AccessToken).Subject, tokens);
    }

    private async Task<CreatedApiKey> CreateKeyAsync(Session session, string scope = ApiKeyScopes.Write, string name = "CI")
        => (await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new CreateApiKeyRequest(name, scope, null)).ToUrl("/api/organisation/api-keys");
            s.WithBearerToken(session.AccessToken);
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<CreatedApiKey>()!;

    private Task<IScenarioResult> WithKeyAsync(string key, HttpMethod method, string url, object? body, HttpStatusCode expected)
        => fixture.Host.Scenario(s =>
        {
            if (method == HttpMethod.Post)
            {
                s.Post.Json(body ?? new { }).ToUrl(url);
            }
            else
            {
                s.Get.Url(url);
            }

            s.WithRequestHeader("Authorization", $"Bearer {key}");
            s.StatusCodeShouldBe(expected);
        });

    private Task<McpClient> McpClientAsync(string authorization) => fixture.ConnectMcpAsync(authorization);

    private static T ResultOf<T>(CallToolResult result)
    {
        Assert.NotEqual(true, result.IsError);
        var json = result.StructuredContent is { } structured
            ? structured.ToString()
            : Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;
        return JsonSerializer.Deserialize<T>(json, JsonSerializerOptions.Web)!;
    }

    private static string ErrorOf(CallToolResult result)
    {
        Assert.True(result.IsError);
        return Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;
    }

    [Fact]
    public async Task a_key_works_like_its_creator_in_its_organisation_and_is_only_shown_once()
    {
        var owner = await SignUpAsync();
        var created = await CreateKeyAsync(owner);
        Assert.StartsWith(ApiKeySecrets.Prefix, created.Key, StringComparison.Ordinal);
        Assert.StartsWith(created.ApiKey.Hint, created.Key, StringComparison.Ordinal);

        await WithKeyAsync(created.Key, HttpMethod.Post, "/api/todos", new CreateTodo("From a script"), HttpStatusCode.Created);
        var todos = (await WithKeyAsync(created.Key, HttpMethod.Get, "/api/todos", null, HttpStatusCode.OK)).ReadAsJson<List<Todo>>()!;
        Assert.Equal("From a script", Assert.Single(todos).Title);

        // The list never shows the key, only its start; and it records when it was used.
        var listed = (await fixture.Host.Scenario(s =>
        {
            s.Get.Url("/api/organisation/api-keys");
            s.WithBearerToken(owner.AccessToken);
            s.StatusCodeShouldBeOk();
        }));
        Assert.DoesNotContain(created.Key, listed.ReadAsText(), StringComparison.Ordinal);
        Assert.NotNull(Assert.Single(listed.ReadAsJson<List<ApiKeySummary>>()!).LastUsedAt);

        // Another organisation's data stays out of reach.
        var other = await SignUpAsync();
        var otherKey = await CreateKeyAsync(other);
        Assert.Empty((await WithKeyAsync(otherKey.Key, HttpMethod.Get, "/api/todos", null, HttpStatusCode.OK)).ReadAsJson<List<Todo>>()!);
    }

    [Fact]
    public async Task keys_only_reach_the_paths_they_are_for_and_read_keys_only_read()
    {
        var owner = await SignUpAsync();
        var read = await CreateKeyAsync(owner, ApiKeyScopes.Read);

        await WithKeyAsync(read.Key, HttpMethod.Get, "/api/todos", null, HttpStatusCode.OK);
        await WithKeyAsync(read.Key, HttpMethod.Post, "/api/todos", new CreateTodo("Nope"), HttpStatusCode.Forbidden);

        // A key can't manage the account, the organisation or other keys.
        await WithKeyAsync(read.Key, HttpMethod.Get, "/api/organisation", null, HttpStatusCode.Forbidden);
        await WithKeyAsync(read.Key, HttpMethod.Get, "/api/organisation/api-keys", null, HttpStatusCode.Forbidden);
        await WithKeyAsync(read.Key, HttpMethod.Get, "/api/account/me", null, HttpStatusCode.Forbidden);

        // A made-up key is refused.
        await WithKeyAsync(ApiKeySecrets.Generate(), HttpMethod.Get, "/api/todos", null, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task revoking_a_key_stops_it_at_once_and_rotating_keeps_the_old_one_for_a_while()
    {
        var owner = await SignUpAsync();
        var first = await CreateKeyAsync(owner, name: "Deploys");

        var rotated = (await fixture.Host.Scenario(s =>
        {
            s.Post.Url($"/api/organisation/api-keys/{first.ApiKey.Id}/rotate");
            s.WithBearerToken(owner.AccessToken);
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<CreatedApiKey>()!;
        Assert.Equal("Deploys", rotated.ApiKey.Name);
        Assert.NotEqual(first.Key, rotated.Key, StringComparer.Ordinal);

        // Both work during the grace period; the old one now has an end.
        await WithKeyAsync(first.Key, HttpMethod.Get, "/api/todos", null, HttpStatusCode.OK);
        await WithKeyAsync(rotated.Key, HttpMethod.Get, "/api/todos", null, HttpStatusCode.OK);
        var keys = (await fixture.Host.Scenario(s =>
        {
            s.Get.Url("/api/organisation/api-keys");
            s.WithBearerToken(owner.AccessToken);
        })).ReadAsJson<List<ApiKeySummary>>()!;
        Assert.NotNull(keys.Single(k => k.Id == first.ApiKey.Id).ExpiresAt);

        await fixture.Host.Scenario(s =>
        {
            s.Delete.Url($"/api/organisation/api-keys/{rotated.ApiKey.Id}");
            s.WithBearerToken(owner.AccessToken);
            s.StatusCodeShouldBe(HttpStatusCode.NoContent);
        });
        await WithKeyAsync(rotated.Key, HttpMethod.Get, "/api/todos", null, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task members_cannot_manage_keys_and_a_key_stops_when_its_creator_leaves()
    {
        var owner = await SignUpAsync();
        var admin = await SignUpAsync();
        var member = await SignUpAsync();
        using (var scope = fixture.Host.Services.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IOrganisationStore>();
            foreach (var (session, role) in new[] { (admin, OrganisationRoles.Admin), (member, OrganisationRoles.Member) })
            {
                await store.AddMembershipAsync(new Membership
                {
                    Id = Guid.CreateVersion7(),
                    OrganisationId = owner.OrganisationId,
                    UserId = session.UserId,
                    Role = role,
                    JoinedAt = DateTimeOffset.UtcNow,
                }, CancellationToken.None);
            }
        }

        var adminSession = await SwitchAsync(admin, owner.OrganisationId);
        var memberSession = await SwitchAsync(member, owner.OrganisationId);
        Assert.Equal(owner.OrganisationId, adminSession.OrganisationId);

        await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new CreateApiKeyRequest("Mine", ApiKeyScopes.Read, null)).ToUrl("/api/organisation/api-keys");
            s.WithBearerToken(memberSession.AccessToken);
            s.StatusCodeShouldBe(HttpStatusCode.Forbidden);
        });

        var key = await CreateKeyAsync(adminSession);
        await WithKeyAsync(key.Key, HttpMethod.Get, "/api/todos", null, HttpStatusCode.OK);

        await fixture.Host.Scenario(s =>
        {
            s.Delete.Url($"/api/organisation/members/{admin.UserId}");
            s.WithBearerToken(owner.AccessToken);
            s.StatusCodeShouldBe(HttpStatusCode.NoContent);
        });
        await WithKeyAsync(key.Key, HttpMethod.Get, "/api/todos", null, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task a_key_stops_working_while_an_admin_has_its_creator_locked()
    {
        var creator = await SignUpAsync();
        var key = await CreateKeyAsync(creator);
        var configuration = fixture.Host.Services.GetRequiredService<IConfiguration>();
        var admin = (await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new LoginRequest(configuration["DevelopmentUser:Email"]!, configuration["DevelopmentUser:Password"]!)).ToUrl("/api/auth/login");
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<LoginResponse>()!;

        Task AdminAsync(string action) => fixture.Host.Scenario(s =>
        {
            s.Post.Url($"/api/admin/users/{creator.UserId}/{action}");
            s.WithBearerToken(admin.AccessToken);
            s.StatusCodeShouldBe(HttpStatusCode.NoContent);
        });

        await AdminAsync("lock");
        await WithKeyAsync(key.Key, HttpMethod.Get, "/api/todos", null, HttpStatusCode.Unauthorized);

        await AdminAsync("unlock");
        await WithKeyAsync(key.Key, HttpMethod.Get, "/api/todos", null, HttpStatusCode.OK);
    }

    private async Task<Session> SwitchAsync(Session session, Guid organisationId)
    {
        var tokens = (await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new SwitchOrganisationRequest(organisationId, session.Tokens.RefreshToken)).ToUrl("/api/organisations/switch");
            s.WithBearerToken(session.AccessToken);
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<LoginResponse>()!;
        return session with { Tokens = tokens };
    }

    [Fact]
    public async Task an_assistant_lists_adds_and_completes_todos_through_mcp()
    {
        var owner = await SignUpAsync();
        var key = await CreateKeyAsync(owner);
        await using var client = await McpClientAsync($"Bearer {key.Key}");

        var tools = await client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);
        // Among them: an app adds its own (McpContractTests has the whole list).
        Assert.Subset(tools.Select(t => t.Name).ToHashSet(StringComparer.Ordinal), new HashSet<string>(["add_todo", "complete_todo", "list_todos"], StringComparer.Ordinal));

        var added = ResultOf<TodoSummary>(await client.CallToolAsync("add_todo", new Dictionary<string, object?>(StringComparer.Ordinal) { ["title"] = "Asked by an assistant" }, cancellationToken: TestContext.Current.CancellationToken));
        Assert.False(added.IsComplete);

        var completed = ResultOf<TodoSummary>(await client.CallToolAsync("complete_todo", new Dictionary<string, object?>(StringComparer.Ordinal) { ["id"] = added.Id }, cancellationToken: TestContext.Current.CancellationToken));
        Assert.True(completed.IsComplete);

        var listed = ResultOf<TodoList>(await client.CallToolAsync("list_todos", cancellationToken: TestContext.Current.CancellationToken));
        Assert.True(Assert.Single(listed.Items).IsComplete);

        // The same Todo through the HTTP API, as the organisation's members see it.
        var todos = (await WithKeyAsync(key.Key, HttpMethod.Get, "/api/todos", null, HttpStatusCode.OK)).ReadAsJson<List<Todo>>()!;
        Assert.Equal("Asked by an assistant", Assert.Single(todos).Title);

        Assert.Contains("200", ErrorOf(await client.CallToolAsync("add_todo", new Dictionary<string, object?>(StringComparer.Ordinal) { ["title"] = new string('x', 201) }, cancellationToken: TestContext.Current.CancellationToken)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task a_long_list_is_cut_and_can_be_searched()
    {
        var owner = await SignUpAsync();
        var key = await CreateKeyAsync(owner);
        await using var client = await McpClientAsync($"Bearer {key.Key}");
        foreach (var title in new[] { "Buy milk", "Buy 100% juice", "Call Sam" })
        {
            ResultOf<TodoSummary>(await client.CallToolAsync("add_todo", new Dictionary<string, object?>(StringComparer.Ordinal) { ["title"] = title }, cancellationToken: TestContext.Current.CancellationToken));
        }

        async Task<TodoList> ListAsync(params (string Name, object Value)[] arguments)
            => ResultOf<TodoList>(await client.CallToolAsync("list_todos", arguments.ToDictionary(a => a.Name, a => (object?)a.Value, StringComparer.Ordinal), cancellationToken: TestContext.Current.CancellationToken));

        var newest = await ListAsync(("limit", 1));
        Assert.Equal(("Call Sam", 3), (Assert.Single(newest.Items).Title, newest.Total));
        Assert.Equal(2, (await ListAsync(("search", "buy"))).Total);
        // Text, not a pattern.
        Assert.Equal("Buy 100% juice", Assert.Single((await ListAsync(("search", "0% j"))).Items).Title);
        Assert.Equal(0, (await ListAsync(("search", "%milk%"))).Total);
        Assert.Equal(0, (await ListAsync(("isComplete", true))).Total);
    }

    [Fact]
    public async Task a_todo_is_a_resource_and_planning_the_day_a_prompt_both_logged()
    {
        var owner = await SignUpAsync();
        var key = await CreateKeyAsync(owner);
        var other = await CreateKeyAsync(await SignUpAsync());
        await using var client = await McpClientAsync($"Bearer {key.Key}");
        var added = ResultOf<TodoSummary>(await client.CallToolAsync("add_todo", new Dictionary<string, object?>(StringComparer.Ordinal) { ["title"] = "By address" }, cancellationToken: TestContext.Current.CancellationToken));
        var address = $"todo://{added.Id}";

        var read = await client.ReadResourceAsync(address, cancellationToken: TestContext.Current.CancellationToken);
        var text = Assert.IsType<TextResourceContents>(Assert.Single(read.Contents)).Text;
        Assert.Equal(added, JsonSerializer.Deserialize<TodoSummary>(text, JsonSerializerOptions.Web));

        var prompt = await client.GetPromptAsync("plan_my_day", new Dictionary<string, object?>(StringComparer.Ordinal) { ["focus"] = "the launch" }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Contains("the launch", Assert.IsType<TextContentBlock>(Assert.Single(prompt.Messages).Content).Text, StringComparison.Ordinal);

        // Another organisation's key can't read it by its address.
        await using (var stranger = await McpClientAsync($"Bearer {other.Key}"))
        {
            var refused = await Assert.ThrowsAnyAsync<McpException>(async () => await stranger.ReadResourceAsync(address, cancellationToken: TestContext.Current.CancellationToken));
            Assert.Contains("no Todo", refused.Message, StringComparison.Ordinal);
        }

        var log = (await fixture.Host.Scenario(s =>
        {
            s.Get.Url("/api/organisation/ai-activity");
            s.WithBearerToken(owner.AccessToken);
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<McpToolCallList>()!;
        Assert.Equal(["plan_my_day", address, "add_todo"], log.Calls.Select(c => c.Tool), StringComparer.Ordinal);

        // Whatever is asked for is logged, however long.
        await Assert.ThrowsAnyAsync<McpException>(async () => await client.ReadResourceAsync("todo://" + new string('x', 400), cancellationToken: TestContext.Current.CancellationToken));
        var latest = (await fixture.Host.Scenario(s =>
        {
            s.Get.Url("/api/organisation/ai-activity");
            s.WithBearerToken(owner.AccessToken);
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<McpToolCallList>()!.Calls[0];
        Assert.Equal((McpToolCall.MaxToolLength, false), (latest.Tool.Length, latest.Succeeded));
    }

    [Fact]
    public async Task owners_see_every_tool_call_an_assistant_made_but_members_do_not()
    {
        var owner = await SignUpAsync();
        var key = await CreateKeyAsync(owner, name: "Claude on my laptop");
        await using (var client = await McpClientAsync($"Bearer {key.Key}"))
        {
            await client.CallToolAsync("add_todo", new Dictionary<string, object?>(StringComparer.Ordinal) { ["title"] = "Logged" }, cancellationToken: TestContext.Current.CancellationToken);
            await client.CallToolAsync("complete_todo", new Dictionary<string, object?>(StringComparer.Ordinal) { ["id"] = Guid.NewGuid() }, cancellationToken: TestContext.Current.CancellationToken);
        }

        var log = (await fixture.Host.Scenario(s =>
        {
            s.Get.Url("/api/organisation/ai-activity");
            s.WithBearerToken(owner.AccessToken);
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<McpToolCallList>()!;
        Assert.Equal(2, log.Total);

        // Newest first: the failed call, then the one that worked.
        var (failed, added) = (log.Calls[0], log.Calls[1]);
        Assert.Equal("complete_todo", failed.Tool);
        Assert.False(failed.Succeeded);
        Assert.Contains("no Todo", failed.Error, StringComparison.Ordinal);
        Assert.Equal("add_todo", added.Tool);
        Assert.True(added.Succeeded);
        Assert.Null(added.Error);
        Assert.Contains("Logged", added.Arguments, StringComparison.Ordinal);
        Assert.Equal(McpCallers.ApiKey, added.Via);
        Assert.Equal("Claude on my laptop", added.CredentialName);
        Assert.NotNull(added.Person);

        // A member doesn't see it, and a key can't read it either.
        var member = await SignUpAsync();
        using (var scope = fixture.Host.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<IOrganisationStore>().AddMembershipAsync(new Membership
            {
                Id = Guid.CreateVersion7(),
                OrganisationId = owner.OrganisationId,
                UserId = member.UserId,
                Role = OrganisationRoles.Member,
                JoinedAt = DateTimeOffset.UtcNow,
            }, CancellationToken.None);
        }

        var memberSession = await SwitchAsync(member, owner.OrganisationId);
        await fixture.Host.Scenario(s =>
        {
            s.Get.Url("/api/organisation/ai-activity");
            s.WithBearerToken(memberSession.AccessToken);
            s.StatusCodeShouldBe(HttpStatusCode.Forbidden);
        });
        await WithKeyAsync(key.Key, HttpMethod.Get, "/api/organisation/ai-activity", null, HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task owners_download_the_organisation_data_without_any_keys_or_secrets()
    {
        var owner = await SignUpAsync();
        var key = await CreateKeyAsync(owner);
        await WithKeyAsync(key.Key, HttpMethod.Post, "/api/todos", new CreateTodo("In the download"), HttpStatusCode.Created);

        var result = await fixture.Host.Scenario(s =>
        {
            s.Get.Url("/api/organisation/export");
            s.WithBearerToken(owner.AccessToken);
            s.StatusCodeShouldBeOk();
        });
        var text = result.ReadAsText();
        Assert.DoesNotContain(key.Key, text, StringComparison.Ordinal);
        Assert.DoesNotContain("SecretHash", text, StringComparison.OrdinalIgnoreCase);

        using var file = JsonDocument.Parse(text);
        Assert.Contains("In the download", file.RootElement.GetProperty("todos").ToString(), StringComparison.Ordinal);
        Assert.Single(file.RootElement.GetProperty("organisation").GetProperty("members").EnumerateArray());
        Assert.Equal("CI", Assert.Single(file.RootElement.GetProperty("integrations").GetProperty("apiKeys").EnumerateArray()).GetProperty("name").GetString());
        Assert.True(file.RootElement.TryGetProperty("billing", out _));
    }

    [Fact]
    public async Task mcp_needs_an_api_key_and_read_keys_cannot_change_anything()
    {
        var owner = await SignUpAsync();

        // A user's login isn't accepted at /mcp.
        await Assert.ThrowsAnyAsync<Exception>(() => McpClientAsync($"Bearer {owner.AccessToken}"));

        var read = await CreateKeyAsync(owner, ApiKeyScopes.Read);
        await using var client = await McpClientAsync($"Bearer {read.Key}");
        Assert.Empty(ResultOf<TodoList>(await client.CallToolAsync("list_todos", cancellationToken: TestContext.Current.CancellationToken)).Items);
        Assert.Contains("only read", ErrorOf(await client.CallToolAsync("add_todo", new Dictionary<string, object?>(StringComparer.Ordinal) { ["title"] = "Nope" }, cancellationToken: TestContext.Current.CancellationToken)), StringComparison.Ordinal);

        // The refusal is in the organisation's log too.
        var log = (await fixture.Host.Scenario(s =>
        {
            s.Get.Url("/api/organisation/ai-activity");
            s.WithBearerToken(owner.AccessToken);
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<McpToolCallList>()!;
        Assert.False(log.Calls.Single(c => c.Tool == "add_todo").Succeeded);
    }

    // An MCP client that isn't signed in is told where to find out how to sign in (RFC 9728).
    [Fact]
    public async Task mcp_tells_a_client_without_credentials_where_to_sign_in()
    {
        var challenge = await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new { jsonrpc = "2.0", id = 1, method = "ping" }).ToUrl(IntegrationsSetup.McpPath);
            s.WithRequestHeader("Accept", "application/json, text/event-stream");
            s.StatusCodeShouldBe(HttpStatusCode.Unauthorized);
        });
        Assert.Contains("resource_metadata=", string.Join(' ', challenge.Context.Response.Headers.WWWAuthenticate.ToArray()), StringComparison.Ordinal);

        var document = (await fixture.Host.Scenario(s =>
        {
            s.Get.Url("/.well-known/oauth-protected-resource/mcp");
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<JsonElement>();
        Assert.EndsWith("/mcp", document.GetProperty("resource").GetString(), StringComparison.Ordinal);
        Assert.Equal(2, document.GetProperty("scopes_supported").GetArrayLength());
        Assert.Single(document.GetProperty("authorization_servers").EnumerateArray());
    }

    private Task SetAiAssistantsAsync(Session owner, bool allowed)
        => fixture.Host.Scenario(s =>
        {
            s.Put.Json(new AllowAiAssistantsRequest(allowed)).ToUrl("/api/organisation/ai-assistants");
            s.WithBearerToken(owner.AccessToken);
            s.StatusCodeShouldBe(HttpStatusCode.NoContent);
        });

    // The owner's switch: off, /mcp refuses the organisation's keys at once; the rest of the API doesn't.
    [Fact]
    public async Task an_owner_can_turn_off_ai_assistants()
    {
        var owner = await SignUpAsync();
        var created = await CreateKeyAsync(owner);

        await SetAiAssistantsAsync(owner, false);
        await Assert.ThrowsAnyAsync<Exception>(() => McpClientAsync($"Bearer {created.Key}"));
        await WithKeyAsync(created.Key, HttpMethod.Get, "/api/todos", null, HttpStatusCode.OK);
        var organisation = (await fixture.Host.Scenario(s =>
        {
            s.Get.Url("/api/organisation");
            s.WithBearerToken(owner.AccessToken);
        })).ReadAsJson<CurrentOrganisation>()!;
        Assert.False(organisation.AllowAiAssistants);

        await SetAiAssistantsAsync(owner, true);
        await using var client = await McpClientAsync($"Bearer {created.Key}");
        Assert.NotEmpty(await client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken));
    }

    // The back office's switch (or a plan without the feature): keys, /mcp and adding keys are refused.
    [Fact]
    public async Task integrations_turned_off_for_an_organisation_refuse_its_keys()
    {
        var owner = await SignUpAsync();
        var created = await CreateKeyAsync(owner);
        using (var scope = fixture.Host.Services.CreateScope())
        {
            var id = FeatureOverride.IdFor(FeatureScopes.Organisation, owner.OrganisationId.ToString(), PlanFeatures.Integrations);
            await scope.ServiceProvider.GetRequiredService<IBillingStore>().SetFeatureOverrideAsync(
                id,
                new FeatureOverride { Id = id, Feature = PlanFeatures.Integrations, Scope = FeatureScopes.Organisation, ScopeKey = owner.OrganisationId.ToString(), Enabled = false, UpdatedAt = DateTimeOffset.UtcNow },
                TestContext.Current.CancellationToken);
        }

        await WithKeyAsync(created.Key, HttpMethod.Get, "/api/todos", null, HttpStatusCode.PaymentRequired);
        await Assert.ThrowsAnyAsync<Exception>(() => McpClientAsync($"Bearer {created.Key}"));
        await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new CreateApiKeyRequest("Another", ApiKeyScopes.Read, null)).ToUrl("/api/organisation/api-keys");
            s.WithBearerToken(owner.AccessToken);
            s.StatusCodeShouldBe(HttpStatusCode.PaymentRequired);
        });
    }

    [Fact]
    public async Task only_an_owner_turns_off_ai_assistants()
        => await fixture.Host.Scenario(s =>
        {
            s.Put.Json(new AllowAiAssistantsRequest(false)).ToUrl("/api/organisation/ai-assistants");
            s.StatusCodeShouldBe(HttpStatusCode.Unauthorized);
        });

    [Fact]
    public async Task a_password_reset_ends_the_persons_keys()
    {
        var creator = await SignUpAsync();
        var key = await CreateKeyAsync(creator);
        var email = new JsonWebToken(creator.AccessToken).GetClaim("email").Value;

        await fixture.Host.ExecuteAndWaitAsync(() => fixture.Host.Scenario(s =>
        {
            s.Post.Json(new ForgotPasswordRequest(email)).ToUrl("/api/auth/forgot-password");
            s.StatusCodeShouldBe(HttpStatusCode.Accepted);
        }));
        var query = fixture.Emails.LinkQuery(email, "/reset-password");
        await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new ResetPasswordRequest(email, query["token"]!, "An0ther-P@ssword!")).ToUrl("/api/auth/reset-password");
            s.StatusCodeShouldBe(HttpStatusCode.NoContent);
        });

        await WithKeyAsync(key.Key, HttpMethod.Get, "/api/todos", null, HttpStatusCode.Unauthorized);
    }
}
