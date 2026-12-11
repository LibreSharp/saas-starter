using System.ComponentModel;
using System.Text.Json;
using ApiHost.Billing;
using ApiHost.Features.Todos;
using ApiHost.Integrations.Webhooks;
using Marten;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using Wolverine;
using Wolverine.Marten.Publishing;

namespace ApiHost.Integrations.Mcp;

// The organisation's Todos as MCP tools, so an AI assistant given an API key can list, add and
// complete them. Each tool follows the same rules as the HTTP endpoints (validation, plan limits,
// realtime updates) and works in the key's organisation only.
[McpServerToolType]
[McpServerResourceType]
public class TodoTools(IHttpContextAccessor http, IDocumentStore store, OutboxedSessionFactory sessions, IMessageBus bus, Entitlements entitlements)
{
    [McpServerTool(Name = "list_todos", ReadOnly = true, UseStructuredContent = true), Description("Lists the organisation's Todos, newest first, with their ids and whether each is complete. 'total' counts all that match, which may be more than are listed.")]
    public async Task<TodoList> ListTodos(
        [Description("Only Todos whose title contains this.")] string? search = null,
        [Description("true for only the completed ones, false for only the open ones.")] bool? isComplete = null,
        [Description("The most to list (1 to 100).")] int limit = TodoList.DefaultLimit,
        CancellationToken cancellationToken = default)
    {
        await using var session = store.QuerySession(Caller.OrganisationId.ToString());
        IQueryable<Todo> query = session.Query<Todo>();
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(t => t.Title.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        if (isComplete is { } complete)
        {
            query = query.Where(t => t.IsComplete == complete);
        }

        var total = await query.CountAsync(cancellationToken);
        var todos = await query.OrderByDescending(t => t.Id).Take(Math.Clamp(limit, 1, TodoList.MaxLimit)).ToListAsync(cancellationToken);
        return new TodoList([.. todos.Select(TodoSummary.Of)], total);
    }

    // The same Todo by address, for a person to attach to a conversation.
    [McpServerResource(UriTemplate = "todo://{id}", Name = "todo", MimeType = "application/json"), Description("One of the organisation's Todos.")]
    public async Task<string> ReadTodo(Guid id, CancellationToken cancellationToken)
    {
        await using var session = store.QuerySession(Caller.OrganisationId.ToString());
        var todo = await session.LoadAsync<Todo>(id, cancellationToken) ?? throw new McpException($"There is no Todo with id {id}.");
        return JsonSerializer.Serialize(TodoSummary.Of(todo), JsonSerializerOptions.Web);
    }

    [McpServerTool(Name = "add_todo", UseStructuredContent = true), Description("Adds a Todo to the organisation's list, and returns it.")]
    public async Task<TodoSummary> AddTodo([Description("What needs doing (up to 200 characters).")] string title, CancellationToken cancellationToken)
    {
        var caller = Caller;
        McpRules.Validate(new CreateTodoValidator(), new CreateTodo(title));
        await McpRules.RequireRoomAsync(entitlements, caller.OrganisationId, PlanLimits.OpenTodos, 1, cancellationToken);

        // As CreateTodoEndpoint does: a new event stream, a realtime update for open tabs, and an
        // event for the organisation's webhooks.
        var id = Guid.CreateVersion7();
        await using var session = OpenSession(caller);
        session.Events.StartStream<Todo>(id, new TodoCreated(title, caller.UserId));
        await PublishAsync([
            TodoNotifications.Changed(id, caller.OrganisationId.ToString()),
            WebhookEvents.Raise(caller.OrganisationId, WebhookEvents.TodoCreated, new TodoWebhookData(id, title, false)),
        ]);
        await session.SaveChangesAsync(cancellationToken);
        return new TodoSummary(id, title, false);
    }

    [McpServerTool(Name = "complete_todo", Idempotent = true, UseStructuredContent = true), Description("Marks one of the organisation's Todos as complete.")]
    public async Task<TodoSummary> CompleteTodo([Description("The Todo's id, from list_todos.")] Guid id, CancellationToken cancellationToken)
    {
        var caller = Caller;
        await using var session = OpenSession(caller);
        var stream = await session.Events.FetchForWriting<Todo>(id, cancellationToken);
        var todo = stream.Aggregate ?? throw new McpException($"There is no Todo with id {id}. Use list_todos to find ids.");

        // The endpoint's own decision: no event if it's already complete.
        var (_, events, messages) = CompleteTodoEndpoint.Post(todo);
        stream.AppendMany(events.ToArray());
        await PublishAsync(messages);
        await session.SaveChangesAsync(cancellationToken);
        return new TodoSummary(todo.Id, todo.Title, true);
    }

    private McpCaller Caller => McpCaller.Of(http);

    // A session for the key's organisation whose messages go out through the outbox when it saves.
    private IDocumentSession OpenSession(McpCaller caller)
    {
        bus.TenantId = caller.OrganisationId.ToString();
        return sessions.OpenSession(bus);
    }

    private async Task PublishAsync(IEnumerable<object> messages)
    {
        foreach (var message in messages)
        {
            await bus.PublishAsync(message);
        }
    }
}
