using ApiHost.Identity;
using ModelContextProtocol.Authentication;

namespace ApiHost.Integrations.Mcp;

// What an MCP client learns from /.well-known/oauth-protected-resource: this endpoint is the
// protected resource, which authorization server signs people in, and the scopes it understands.
// The addresses come from App:ClientUrl (never the request's Host header, which the caller
// chooses; see ClientUrl).
public static class McpResource
{
    public const string Path = IntegrationsSetup.McpPath;

    // What a token may do on /mcp: read tools, and tools that change things.
    public const string ReadScope = "mcp:read";
    public const string WriteScope = "mcp:write";

    public static ProtectedResourceMetadata Metadata(HttpContext context)
    {
        var origin = ClientUrl.For(context.RequestServices.GetRequiredService<IConfiguration>(), context);
        return new ProtectedResourceMetadata
        {
            Resource = origin + Path,
            AuthorizationServers = [origin],
            ScopesSupported = [ReadScope, WriteScope],
            BearerMethodsSupported = ["header"],
        };
    }
}
