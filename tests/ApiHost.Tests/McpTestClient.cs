using Alba;
using ApiHost.Features.Integrations;
using ApiHost.Integrations;
using ApiHost.Integrations.ApiKeys;
using ModelContextProtocol.Client;

namespace ApiHost.Tests;

// --Auth saas only (excluded otherwise by template.json): an MCP client for tests of tools,
// resources and prompts, talking to the app in memory as an assistant would.
public static class McpTestClient
{
    // For an "Authorization" header: "Bearer " and an API key or access token.
    public static async Task<McpClient> ConnectMcpAsync(this AppFixture fixture, string authorization)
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

    // A new user's assistant, in an organisation of its own, with a key of that scope.
    public static async Task<McpClient> NewAssistantAsync(this AppFixture fixture, string scope = ApiKeyScopes.Write)
    {
        var token = await fixture.CreateUserAndGetAccessTokenAsync();
        var key = (await fixture.Host.Scenario(s =>
        {
            s.Post.Json(new CreateApiKeyRequest("Test", scope, null)).ToUrl("/api/organisation/api-keys");
            s.WithBearerToken(token);
            s.StatusCodeShouldBeOk();
        })).ReadAsJson<CreatedApiKey>()!;
        return await fixture.ConnectMcpAsync($"Bearer {key.Key}");
    }
}
