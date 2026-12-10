using ApiHost.Data.EfCore;
using Microsoft.EntityFrameworkCore;

namespace ApiHost.Integrations.Mcp;

// An ordinary (not tenanted) table (Data/EfCore/AppDbContext.cs), indexed by organisation and time.
public class McpToolCallLog(AppDbContext db) : IMcpToolCallLog
{
    public async Task RecordAsync(McpToolCall call, DateTimeOffset deleteBefore, CancellationToken cancellationToken)
    {
        await db.McpToolCalls.Where(c => c.OrganisationId == call.OrganisationId && c.At < deleteBefore).ExecuteDeleteAsync(cancellationToken);
        db.McpToolCalls.Add(call);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<McpToolCallPage> ListAsync(Guid organisationId, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = db.McpToolCalls.AsNoTracking().Where(c => c.OrganisationId == organisationId);
        var total = await query.CountAsync(cancellationToken);
        var calls = await query.OrderByDescending(c => c.At)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        return new McpToolCallPage(calls, total, page, pageSize);
    }

    public Task DeleteOrganisationAsync(Guid organisationId, CancellationToken cancellationToken)
        => db.McpToolCalls.Where(c => c.OrganisationId == organisationId).ExecuteDeleteAsync(cancellationToken);
}
