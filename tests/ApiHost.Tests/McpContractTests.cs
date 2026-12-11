using System.Text;
using System.Text.Json;
using Alba;
using ApiHost.Features.Auth;
using ApiHost.Features.Integrations;
using ApiHost.Identity;
using ApiHost.Integrations;
using ApiHost.Integrations.ApiKeys;
using ApiHost.Integrations.Mcp;
using ModelContextProtocol.Client;

namespace ApiHost.Tests;

// --Auth saas only (excluded otherwise by template.json). What assistants, and the people who
// connected them, rely on at /mcp: the path, the scopes, and the names, arguments and results of the
// tools, resources and prompts. If this fails, you changed that contract. Adding something only
// needs the line below; renaming or removing something, or requiring a new argument, breaks whoever
// uses it, so say so in your release notes.
[Collection("api")]
public class McpContractTests(AppFixture fixture)
{
    // "?" marks an argument that can be left out; "read" and "write" the scope a tool needs.
    private const string Contract = """
        path /mcp
        scopes mcp:read mcp:write
        tool add_todo write (title: string) -> {id: string, title: string, isComplete: boolean}
        tool complete_todo write (id: string) -> {id: string, title: string, isComplete: boolean}
        tool list_todos read (search?: string|null, isComplete?: boolean|null, limit?: integer) -> {items: [{id: string, title: string, isComplete: boolean}], total: integer}
        resource todo todo://{id} application/json
        prompt plan_my_day (focus?)
        """;

    [Fact]
    public async Task the_mcp_endpoint_keeps_its_contract()
    {
        await using var client = await ConnectAsync();
        var cancellationToken = TestContext.Current.CancellationToken;
        var tools = await client.ListToolsAsync(cancellationToken: cancellationToken);
        var resources = await client.ListResourcesAsync(cancellationToken: cancellationToken);
        var templates = await client.ListResourceTemplatesAsync(cancellationToken: cancellationToken);
        var prompts = await client.ListPromptsAsync(cancellationToken: cancellationToken);

        string[] lines =
        [
            $"path {IntegrationsSetup.McpPath}",
            $"scopes {McpResource.ReadScope} {McpResource.WriteScope}",
            .. tools.Select(t => Tool(t)).Order(StringComparer.Ordinal),
            .. resources.Select(r => $"resource {r.Name} {r.Uri} {r.MimeType}")
                .Concat(templates.Select(r => $"resource {r.Name} {r.UriTemplate} {r.MimeType}"))
                .Order(StringComparer.Ordinal),
            .. prompts.Select(p => $"prompt {p.Name} ({string.Join(", ", (p.ProtocolPrompt.Arguments ?? []).Select(a => a.Required == true ? a.Name : a.Name + "?"))})")
                .Order(StringComparer.Ordinal),
        ];

        Assert.Equal(Contract.ReplaceLineEndings("\n"), string.Join('\n', lines));
    }

    private static string Tool(McpClientTool tool)
    {
        var scope = tool.ProtocolTool.Annotations?.ReadOnlyHint == true ? "read" : "write";
        var result = tool.ProtocolTool.OutputSchema is { } output ? $" -> {Shape(output)}" : string.Empty;
        return $"tool {tool.Name} {scope} ({Properties(tool.ProtocolTool.InputSchema)}){result}";
    }

    // A JSON schema, briefly: only what a caller depends on, not the descriptions.
    private static string Shape(JsonElement schema)
    {
        if (!schema.TryGetProperty("type", out var type))
        {
            return schema.GetRawText();
        }

        if (type.ValueKind == JsonValueKind.Array)
        {
            var types = type.EnumerateArray().Select(t => t.GetString()!).ToArray();
            if (!types.Contains("object", StringComparer.Ordinal) && !types.Contains("array", StringComparer.Ordinal))
            {
                return string.Join('|', types);
            }
        }

        var name = type.ValueKind == JsonValueKind.Array ? type[0].GetString() : type.GetString();
        return name switch
        {
            "object" => new StringBuilder("{").Append(Properties(schema, markOptional: false)).Append('}').ToString(),
            "array" => $"[{Shape(schema.GetProperty("items"))}]",
            _ => name!,
        };
    }

    private static string Properties(JsonElement schema, bool markOptional = true)
    {
        if (!schema.TryGetProperty("properties", out var properties))
        {
            return string.Empty;
        }

        var required = schema.TryGetProperty("required", out var names)
            ? names.EnumerateArray().Select(n => n.GetString()!).ToArray()
            : [];
        return string.Join(", ", properties.EnumerateObject()
            .Select(p => $"{p.Name}{(markOptional && !required.Contains(p.Name, StringComparer.Ordinal) ? "?" : string.Empty)}: {Shape(p.Value)}"));
    }

    // A new account and a key of its organisation.
    private async Task<McpClient> ConnectAsync()
    {
        const string password = "P@ssword123!";
        var email = $"{Guid.NewGuid():N}@example.com";
        await fixture.RegisterConfirmedUserAsync(email, password);
        var login = (await fixture.Host.Scenario(s => s.Post.Json(new LoginRequest(email, password)).ToUrl("/api/auth/login"))).ReadAsJson<LoginResponse>()!;
        var key = (await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new CreateApiKeyRequest("Contract", ApiKeyScopes.Read, null)).ToUrl("/api/organisation/api-keys");
            s.WithBearerToken(login.AccessToken);
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<CreatedApiKey>()!;

        var http = fixture.Host.Server.CreateClient();
        return await McpClient.CreateAsync(new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(http.BaseAddress!, IntegrationsSetup.McpPath),
                AdditionalHeaders = new Dictionary<string, string>(StringComparer.Ordinal) { ["Authorization"] = $"Bearer {key.Key}" },
            },
            http,
            ownsHttpClient: true));
    }
}
