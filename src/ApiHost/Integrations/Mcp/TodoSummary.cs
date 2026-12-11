using ApiHost.Features.Todos;

namespace ApiHost.Integrations.Mcp;

// What an MCP tool returns about a Todo: only what an assistant needs, not the whole document.
public record TodoSummary(Guid Id, string Title, bool IsComplete)
{
    public static TodoSummary Of(Todo todo) => new(todo.Id, todo.Title, todo.IsComplete);
}

// A list tool answers with at most so many, and says how many there are, so a long list doesn't
// fill the assistant's context and it knows to narrow its search.
public record TodoList(IReadOnlyList<TodoSummary> Items, int Total)
{
    public const int DefaultLimit = 50;
    public const int MaxLimit = 100;
}
