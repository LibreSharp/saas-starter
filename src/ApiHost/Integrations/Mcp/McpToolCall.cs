using System.Diagnostics;
using System.Security.Claims;
using System.Text.Json;
using ApiHost.Identity;
using ApiHost.Integrations.ApiKeys;
using ApiHost.Integrations.OAuth;
using ApiHost.Organisations;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace ApiHost.Integrations.Mcp;

// One call an AI assistant made at /mcp: who, through which key or connected app, which tool (or
// resource or prompt) with which arguments, and whether it worked. Owners and admins read them on the
// organisation page, to see what an assistant did. Kept McpOptions.ToolCallDays.
public class McpToolCall
{
    public Guid Id { get; set; }

    public Guid OrganisationId { get; set; }

    public DateTimeOffset At { get; set; }

    // The person: the key's creator, or the person who connected the app.
    public string UserId { get; set; } = string.Empty;

    // McpCallers.ApiKey or McpCallers.App.
    public string Via { get; set; } = string.Empty;

    // The key's or the connection's id, and its name then (the key's name, or the app's).
    public Guid CredentialId { get; set; }

    public string CredentialName { get; set; } = string.Empty;

    public string Tool { get; set; } = string.Empty;

    // The arguments as JSON, cut to McpToolCall.MaxArgumentsLength.
    public string Arguments { get; set; } = string.Empty;

    public bool Succeeded { get; set; }

    // What the tool answered when it failed, cut to McpToolCall.MaxErrorLength.
    public string? Error { get; set; }

    public int DurationMs { get; set; }

    public const int MaxToolLength = 200;
    public const int MaxArgumentsLength = 2000;
    public const int MaxErrorLength = 500;
}

public static class McpCallers
{
    public const string ApiKey = "key";
    public const string App = "app";
}

public class McpOptions
{
    public const string SectionName = "Mcp";

    // How long tool calls are kept in the organisation's log.
    public int ToolCallDays { get; set; } = 90;
}

public record McpToolCallPage(IReadOnlyList<McpToolCall> Calls, int Total, int Page, int PageSize);

// In Marten or EF Core (McpToolCallLog).
public interface IMcpToolCallLog
{
    // Saves the call, and deletes the organisation's calls made before deleteBefore.
    Task RecordAsync(McpToolCall call, DateTimeOffset deleteBefore, CancellationToken cancellationToken);

    // Newest first.
    Task<McpToolCallPage> ListAsync(Guid organisationId, int page, int pageSize, CancellationToken cancellationToken);

    Task DeleteOrganisationAsync(Guid organisationId, CancellationToken cancellationToken);
}

// Wraps every tools/call, resources/read and prompts/get at /mcp and records it. A call that
// can't be recorded still answers: the log is for reading later, not a gate.
public static class McpToolCallLogging
{
    public static McpRequestHandler<CallToolRequestParams, CallToolResult> ToolCalls(McpRequestHandler<CallToolRequestParams, CallToolResult> next)
        => (context, cancellationToken) => RecordedAsync(next, context, context.Params?.Name, context.Params?.Arguments, ErrorOf, cancellationToken);

    // A resource is named by its address, such as todo://0199...
    public static McpRequestHandler<ReadResourceRequestParams, ReadResourceResult> ResourceReads(McpRequestHandler<ReadResourceRequestParams, ReadResourceResult> next)
        => (context, cancellationToken) => RecordedAsync(next, context, context.Params?.Uri, null, _ => null, cancellationToken);

    public static McpRequestHandler<GetPromptRequestParams, GetPromptResult> Prompts(McpRequestHandler<GetPromptRequestParams, GetPromptResult> next)
        => (context, cancellationToken) => RecordedAsync(next, context, context.Params?.Name, context.Params?.Arguments, _ => null, cancellationToken);

    private static async ValueTask<TResult> RecordedAsync<TParams, TResult>(
        McpRequestHandler<TParams, TResult> next, RequestContext<TParams> context, string? name,
        IDictionary<string, JsonElement>? arguments, Func<TResult, string?> errorOf, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        var succeeded = false;
        string? error = null;
        try
        {
            var result = await next(context, cancellationToken);
            error = errorOf(result);
            succeeded = error is null;
            return result;
        }
        catch (Exception exception)
        {
            error = exception.Message;
            throw;
        }
        finally
        {
            if (context.User is { } user && context.Services is { } services)
            {
                await RecordAsync(services, user, name ?? string.Empty, arguments, succeeded, error, Stopwatch.GetElapsedTime(started));
            }
        }
    }

    private static async Task RecordAsync(IServiceProvider services, ClaimsPrincipal user, string name, IDictionary<string, JsonElement>? arguments, bool succeeded, string? error, TimeSpan duration)
    {
        if (!Guid.TryParse(user.FindFirstValue(ApiKeyClaims.KeyId), out var credentialId))
        {
            return;
        }

        try
        {
            var clock = services.GetRequiredService<TimeProvider>();
            var now = clock.GetUtcNow();
            var call = new McpToolCall
            {
                Id = Guid.CreateVersion7(),
                OrganisationId = user.GetOrganisationId(),
                At = now,
                UserId = user.GetUserId(),
                Via = user.Identity?.AuthenticationType == OAuthAuthenticationHandler.SchemeName ? McpCallers.App : McpCallers.ApiKey,
                CredentialId = credentialId,
                CredentialName = user.FindFirstValue(ApiKeyClaims.Name) ?? string.Empty,
                // The caller chooses it: any address can be asked for.
                Tool = Cut(name, McpToolCall.MaxToolLength),
                Arguments = Cut(arguments is null ? "{}" : JsonSerializer.Serialize(arguments), McpToolCall.MaxArgumentsLength),
                Succeeded = succeeded,
                Error = error is null ? null : Cut(error, McpToolCall.MaxErrorLength),
                DurationMs = (int)Math.Min(duration.TotalMilliseconds, int.MaxValue),
            };

            // A scope of its own: the tool's session may hold changes that failed to save.
            await using var scope = services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
            var days = scope.ServiceProvider.GetRequiredService<IOptions<McpOptions>>().Value.ToolCallDays;
            await scope.ServiceProvider.GetRequiredService<IMcpToolCallLog>().RecordAsync(call, now.AddDays(-days), CancellationToken.None);
        }
        catch (Exception exception)
        {
            services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(McpToolCallLogging))
                .LogWarning(exception, "Couldn't record the MCP call {Tool}", name);
        }
    }

    private static string? ErrorOf(CallToolResult result)
        => result.IsError == true ? string.Join(" ", result.Content.OfType<TextContentBlock>().Select(c => c.Text)) : null;

    private static string Cut(string text, int length) => text.Length <= length ? text : text[..(length - 1)] + "…";
}
