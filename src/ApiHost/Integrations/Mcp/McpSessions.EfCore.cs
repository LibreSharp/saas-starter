using ApiHost.Data.EfCore;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol;
using Wolverine.EntityFrameworkCore;

namespace ApiHost.Integrations.Mcp;

// For tools, resources and prompts, which run outside Wolverine's pipeline: who is calling, and a
// DbContext for their organisation only, with the outbox an endpoint would have.
public class McpSessions(IHttpContextAccessor http, IDbContextOutboxFactory outboxes)
{
    public McpCaller Caller => McpCaller.Of(http);

    // Its DbContext only sees the organisation's data. To change something, finish with SaveAsync.
    public ValueTask<IDbContextOutbox<AppDbContext>> OpenAsync(CancellationToken cancellationToken)
        => outboxes.CreateForTenantAsync<AppDbContext>(Caller.OrganisationId.ToString(), cancellationToken);

    // Saves the DbContext's changes and the messages an endpoint would have returned, together.
    public async Task SaveAsync(IDbContextOutbox<AppDbContext> outbox, IEnumerable<object> messages, CancellationToken cancellationToken)
    {
        foreach (var message in messages)
        {
            await outbox.PublishAsync(message);
        }

        try
        {
            await outbox.SaveChangesAndFlushMessagesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw new McpException(McpRules.ChangedMeanwhile, exception);
        }
    }
}
