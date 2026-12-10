using System.Security.Claims;
using ApiHost.Identity;
using ApiHost.Integrations.Mcp;
using ApiHost.Organisations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Wolverine.Http;

namespace ApiHost.Features.Integrations;

// One tool call as the organisation page lists it. Person is the account's email, or null once the
// account is deleted.
public record McpToolCallSummary(
    Guid Id, DateTimeOffset At, string? Person, string Via, string CredentialName, string Tool, string Arguments, bool Succeeded, string? Error, int DurationMs);

public record McpToolCallList(IReadOnlyList<McpToolCallSummary> Calls, int Total, int Page, int PageSize);

// What AI assistants did in the current organisation, newest first. Owners and admins read it,
// like the API keys. It stays readable when integrations are turned off, so the history isn't lost.
public static class McpToolCallEndpoints
{
    public const int PageSize = 50;

    // Owners and admins: the organisation's tool calls, newest first, 50 a page.
    [Authorize]
    [WolverineGet("/api/organisation/ai-activity")]
    public static async Task<Results<Ok<McpToolCallList>, ForbidHttpResult>> List(
        int? page, ClaimsPrincipal user, IOrganisationStore organisations, IMcpToolCallLog log, UserManager<ApplicationUser> users, CancellationToken cancellationToken)
    {
        var organisationId = user.GetOrganisationId();
        if (await organisations.FindMembershipAsync(organisationId, user.GetUserId(), cancellationToken) is not { } membership
            || !OrganisationRoles.CanManageMembers(membership.Role))
        {
            return TypedResults.Forbid();
        }

        var result = await log.ListAsync(organisationId, Math.Max(page ?? 1, 1), PageSize, cancellationToken);
        var emails = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var userId in result.Calls.Select(c => c.UserId).Distinct(StringComparer.Ordinal))
        {
            emails[userId] = (await users.FindByIdAsync(userId))?.Email;
        }

        var calls = result.Calls
            .Select(c => new McpToolCallSummary(c.Id, c.At, emails[c.UserId], c.Via, c.CredentialName, c.Tool, c.Arguments, c.Succeeded, c.Error, c.DurationMs))
            .ToList();
        return TypedResults.Ok(new McpToolCallList(calls, result.Total, result.Page, result.PageSize));
    }
}
