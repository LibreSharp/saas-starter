using System.Security.Claims;
using ApiHost.Billing;
using ApiHost.Identity;
using ApiHost.Integrations.ApiKeys;
using ApiHost.Organisations;
using FluentValidation;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Wolverine.Http;

namespace ApiHost.Integrations.Mcp;

// Who a request to /mcp comes from: the person behind the API key or connected app, in its
// organisation. A tool reads and writes in that organisation only.
public record McpCaller(ClaimsPrincipal User, Guid OrganisationId)
{
    public string UserId => User.GetUserId();

    public static McpCaller Of(IHttpContextAccessor http)
    {
        var user = http.HttpContext?.User ?? throw new McpException("No request.");
        return new McpCaller(user, user.GetOrganisationId());
    }
}

// The HTTP endpoints' rules, for tools, which run outside Wolverine's pipeline. A broken rule is
// thrown as an McpException, whose message the assistant reads and can act on.
public static class McpRules
{
    public static void Validate<T>(IValidator<T> validator, T request)
    {
        var result = validator.Validate(request);
        if (!result.IsValid)
        {
            throw new McpException(string.Join(" ", result.Errors.Select(e => e.ErrorMessage)));
        }
    }

    // One of PlanLimits, before adding that many.
    public static async Task RequireRoomAsync(Entitlements entitlements, Guid organisationId, string limit, int adding, CancellationToken cancellationToken)
    {
        var problem = await entitlements.RequireRoomAsync(organisationId, limit, adding, cancellationToken);
        if (!ReferenceEquals(problem, WolverineContinue.NoProblems))
        {
            throw new McpException(problem.Detail ?? "The organisation's plan has no room for more.");
        }
    }

    // One of PlanFeatures, for a tool only some plans have.
    public static async Task RequireFeatureAsync(Entitlements entitlements, Guid organisationId, string feature, CancellationToken cancellationToken)
    {
        var problem = await entitlements.RequireFeatureAsync(organisationId, feature, cancellationToken);
        if (!ReferenceEquals(problem, WolverineContinue.NoProblems))
        {
            throw new McpException(problem.Detail ?? "The organisation's plan doesn't include this.");
        }
    }

    // For what only some members may do, such as OrganisationRoles.CanManageMembers.
    public static async Task RequireRoleAsync(IOrganisationStore organisations, McpCaller caller, Func<string, bool> allowed, CancellationToken cancellationToken)
    {
        if (await organisations.FindMembershipAsync(caller.OrganisationId, caller.UserId, cancellationToken) is not { } membership || !allowed(membership.Role))
        {
            throw new McpException("Your role in the organisation doesn't allow this.");
        }
    }

    public const string ChangedMeanwhile = "Someone else changed it at the same moment. Read it again, then retry.";

    public const string ReadOnlyCredential = "You can only read: use an API key with the write scope, or connect again and allow changes.";

    // Wraps every tools/call: a tool not marked ReadOnly needs a key or connection that can write.
    // So a tool changes nothing for a reader even if its author forgot about scopes.
    public static McpRequestHandler<CallToolRequestParams, CallToolResult> RequireWriteScope(McpRequestHandler<CallToolRequestParams, CallToolResult> next)
        => (context, cancellationToken) =>
            context.MatchedPrimitive is McpServerTool { ProtocolTool.Annotations.ReadOnlyHint: not true } or McpServerTool { ProtocolTool.Annotations: null }
                && context.User?.CanWrite() != true
                    ? throw new McpException(ReadOnlyCredential)
                    : next(context, cancellationToken);
}
