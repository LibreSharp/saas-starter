using JasperFx;
using Marten;
using ModelContextProtocol;
using Wolverine;
using Wolverine.Marten.Publishing;

namespace ApiHost.Integrations.Mcp;

// For tools, resources and prompts, which run outside Wolverine's pipeline: who is calling, and
// sessions for their organisation only, with the outbox an endpoint would have.
public class McpSessions(IHttpContextAccessor http, IDocumentStore store, OutboxedSessionFactory sessions, IMessageBus bus)
{
    public McpCaller Caller => McpCaller.Of(http);

    private string Tenant => Caller.OrganisationId.ToString();

    // To read.
    public IQuerySession Query() => store.QuerySession(Tenant);

    // To change something: finish with SaveAsync.
    public IDocumentSession Open()
    {
        bus.TenantId = Tenant;
        return sessions.OpenSession(bus);
    }

    // Saves the session's changes and the messages an endpoint would have returned, together.
    public async Task SaveAsync(IDocumentSession session, IEnumerable<object> messages, CancellationToken cancellationToken)
    {
        foreach (var message in messages)
        {
            await bus.PublishAsync(message);
        }

        try
        {
            await session.SaveChangesAsync(cancellationToken);
        }
        catch (ConcurrencyException exception)
        {
            throw new McpException(McpRules.ChangedMeanwhile, exception);
        }
    }
}
