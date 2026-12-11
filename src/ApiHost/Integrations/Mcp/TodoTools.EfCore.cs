using System.ComponentModel;
using System.Text.Json;
using ApiHost.Billing;
using ApiHost.Data.EfCore;
using ApiHost.Features.Todos;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using Wolverine.EntityFrameworkCore;

namespace ApiHost.Integrations.Mcp;

// The organisation's Todos as MCP tools, so an AI assistant given an API key can list, add and
// complete them. Each tool follows the same rules as the HTTP endpoints (validation, plan limits,
// realtime updates) and works in the key's organisation only.
[McpServerToolType]
[McpServerResourceType]
public class TodoTools(IHttpContextAccessor http, IDbContextOutboxFactory outboxes, Entitlements entitlements)
{
    [McpServerTool(Name = "list_todos", ReadOnly = true, UseStructuredContent = true), Description("Lists the organisation's Todos, newest first, with their ids and whether each is complete. 'total' counts all that match, which may be more than are listed.")]
    public async Task<TodoList> ListTodos(
        [Description("Only Todos whose title contains this.")] string? search = null,
        [Description("true for only the completed ones, false for only the open ones.")] bool? isComplete = null,
        [Description("The most to list (1 to 100).")] int limit = TodoList.DefaultLimit,
        CancellationToken cancellationToken = default)
    {
        var outbox = await OpenAsync(Caller, cancellationToken);
        var query = outbox.DbContext.Todos.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            // The search is text, not a pattern: % and _ stand for themselves.
            var pattern = $"%{search.Replace(@"\", @"\\", StringComparison.Ordinal).Replace("%", @"\%", StringComparison.Ordinal).Replace("_", @"\_", StringComparison.Ordinal)}%";
            query = query.Where(t => EF.Functions.ILike(t.Title, pattern, @"\"));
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
        var outbox = await OpenAsync(Caller, cancellationToken);
        var todo = await outbox.DbContext.Todos.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
            ?? throw new McpException($"There is no Todo with id {id}.");
        return JsonSerializer.Serialize(TodoSummary.Of(todo), JsonSerializerOptions.Web);
    }

    [McpServerTool(Name = "add_todo", UseStructuredContent = true), Description("Adds a Todo to the organisation's list, and returns it.")]
    public async Task<TodoSummary> AddTodo([Description("What needs doing (up to 200 characters).")] string title, CancellationToken cancellationToken)
    {
        var caller = Caller;
        McpRules.Validate(new CreateTodoValidator(), new CreateTodo(title));
        await McpRules.RequireRoomAsync(entitlements, caller.OrganisationId, PlanLimits.OpenTodos, 1, cancellationToken);

        // The endpoint's own code: it decides what to insert, and returns the realtime update for open tabs.
        var outbox = await OpenAsync(caller, cancellationToken);
        var (created, insert, messages) = CreateTodoEndpoint.Post(new CreateTodo(title), caller.User);
        outbox.DbContext.Todos.Add(insert.Entity);
        foreach (var message in messages)
        {
            await outbox.PublishAsync(message);
        }

        await outbox.SaveChangesAndFlushMessagesAsync(cancellationToken);
        return new TodoSummary(created.Id, title, false);
    }

    [McpServerTool(Name = "complete_todo", Idempotent = true, UseStructuredContent = true), Description("Marks one of the organisation's Todos as complete.")]
    public async Task<TodoSummary> CompleteTodo([Description("The Todo's id, from list_todos.")] Guid id, CancellationToken cancellationToken)
    {
        var caller = Caller;
        var outbox = await OpenAsync(caller, cancellationToken);
        var todo = await outbox.DbContext.Todos.FindAsync([id], cancellationToken)
            ?? throw new McpException($"There is no Todo with id {id}. Use list_todos to find ids.");

        var (_, messages) = CompleteTodoEndpoint.Post(todo);
        foreach (var message in messages)
        {
            await outbox.PublishAsync(message);
        }

        await outbox.SaveChangesAndFlushMessagesAsync(cancellationToken);
        return new TodoSummary(todo.Id, todo.Title, true);
    }

    private McpCaller Caller => McpCaller.Of(http);

    // A DbContext for the key's organisation (it only sees that organisation's Todos), whose
    // messages go out through the outbox when it saves.
    private ValueTask<IDbContextOutbox<AppDbContext>> OpenAsync(McpCaller caller, CancellationToken cancellationToken)
        => outboxes.CreateForTenantAsync<AppDbContext>(caller.OrganisationId.ToString(), cancellationToken);
}
