using System.ComponentModel;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Server;

namespace ApiHost.Integrations.Mcp;

// Ready-made requests a person can pick in their assistant, which then uses the tools.
[McpServerPromptType]
public static class TodoPrompts
{
    [McpServerPrompt(Name = "plan_my_day"), Description("Plans the day from the organisation's open Todos.")]
    public static ChatMessage PlanMyDay([Description("What matters most today, if anything.")] string? focus = null)
        => new(ChatRole.User, "Use list_todos to see our open Todos, then suggest what to do today, in order, and why. Don't change any Todo unless I ask."
            + (string.IsNullOrWhiteSpace(focus) ? string.Empty : $" What matters most today: {focus}"));
}
