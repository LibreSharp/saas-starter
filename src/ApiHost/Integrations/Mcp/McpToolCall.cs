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

// One call an AI assistant made to a tool at /mcp: who, through which key or connected app, which
// tool with which arguments, and whether it worked. Owners and admins read them on the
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

// Wraps every tools/call at /mcp and records it. A call that can't be recorded still answers: the
// log is for reading later, not a gate.
public static class McpToolCallLogging
{
    public static McpRequestHandler<CallToolRequestParams, CallToolResult> Filter(McpRequestHandler<CallToolRequestParams, CallToolResult> next)
        => async (context, cancellationToken) =>
        {
            var started = Stopwatch.GetTimestamp();
            CallToolResult? result = null;
            Exception? failure = null;
            try
            {
                result = await next(context, cancellationToken);
                return result;
            }
            catch (Exception exception)
            {
                failure = exception;
                throw;
            }
            finally
            {
                if (context.User is { } user && context.Services is { } services)
                {
                    await RecordAsync(services, user, context.Params, result, failure, Stopwatch.GetElapsedTime(started));
                }
            }
        };

    private static async Task RecordAsync(IServiceProvider services, ClaimsPrincipal user, CallToolRequestParams? request, CallToolResult? result, Exception? failure, TimeSpan duration)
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
                Tool = request?.Name ?? string.Empty,
                Arguments = Cut(request?.Arguments is { } arguments ? JsonSerializer.Serialize(arguments) : "{}", McpToolCall.MaxArgumentsLength),
                Succeeded = failure is null && result is { IsError: not true },
                Error = ErrorOf(result, failure) is { } error ? Cut(error, McpToolCall.MaxErrorLength) : null,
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
                .LogWarning(exception, "Couldn't record a call to the MCP tool {Tool}", request?.Name);
        }
    }

    private static string? ErrorOf(CallToolResult? result, Exception? failure)
        => failure?.Message
            ?? (result is { IsError: true } ? string.Join(" ", result.Content.OfType<TextContentBlock>().Select(c => c.Text)) : null);

    private static string Cut(string text, int length) => text.Length <= length ? text : text[..(length - 1)] + "…";
}
