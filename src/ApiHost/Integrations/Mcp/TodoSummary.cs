using ApiHost.Features.Todos;

namespace ApiHost.Integrations.Mcp;

// What an MCP tool returns about a Todo: only what an assistant needs, not the whole document.
public record TodoSummary(Guid Id, string Title, bool IsComplete)
{
    public static TodoSummary Of(Todo todo) => new(todo.Id, todo.Title, todo.IsComplete);
}
