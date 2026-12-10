using Marten;

namespace ApiHost.Integrations.Mcp;

// Ordinary (not tenanted) Marten documents, indexed by organisation.
public class McpToolCallLog(IDocumentStore store) : IMcpToolCallLog
{
    public async Task RecordAsync(McpToolCall call, DateTimeOffset deleteBefore, CancellationToken cancellationToken)
    {
        await using var session = store.LightweightSession();
        session.DeleteWhere<McpToolCall>(c => c.OrganisationId == call.OrganisationId && c.At < deleteBefore);
        session.Store(call);
        await session.SaveChangesAsync(cancellationToken);
    }

    public async Task<McpToolCallPage> ListAsync(Guid organisationId, int page, int pageSize, CancellationToken cancellationToken)
    {
        await using var session = store.QuerySession();
        var query = session.Query<McpToolCall>().Where(c => c.OrganisationId == organisationId);
        var total = await query.CountAsync(cancellationToken);
        var calls = await query.OrderByDescending(c => c.At)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        return new McpToolCallPage(calls, total, page, pageSize);
    }

    public async Task DeleteOrganisationAsync(Guid organisationId, CancellationToken cancellationToken)
    {
        await using var session = store.LightweightSession();
        session.DeleteWhere<McpToolCall>(c => c.OrganisationId == organisationId);
        await session.SaveChangesAsync(cancellationToken);
    }
}
