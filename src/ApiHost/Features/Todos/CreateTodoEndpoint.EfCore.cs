#if (Saas)
using ApiHost.Billing;
using ApiHost.Integrations.Webhooks;
using ApiHost.Organisations;
using Microsoft.AspNetCore.Mvc;
#endif
#if (Identity)
using System.Security.Claims;
using ApiHost.Identity;
using Microsoft.AspNetCore.Authorization;
#endif
using Wolverine;
using Wolverine.Http;
using Wolverine.Persistence;

namespace ApiHost.Features.Todos;

public static class CreateTodoEndpoint
{
#if (Saas)
    // Plan limits: a new Todo needs room in the organisation's OpenTodos limit, or the request gets
    // 402 Payment Required. Wolverine runs a Validate method ahead of the endpoint, and stops there
    // when it returns a problem.
    public static Task<ProblemDetails> ValidateAsync(ClaimsPrincipal user, Entitlements entitlements, CancellationToken cancellationToken)
        => entitlements.RequireRoomAsync(user.GetOrganisationId(), PlanLimits.OpenTodos, 1, cancellationToken);

#endif
#if (Identity)
    [Authorize]
    [WolverinePost("/api/todos")]
    public static (TodoCreationResponse, Insert<Todo>, OutgoingMessages) Post(CreateTodo command, ClaimsPrincipal user)
#else
    [WolverinePost("/api/todos")]
    public static (TodoCreationResponse, Insert<Todo>, OutgoingMessages) Post(CreateTodo command)
#endif
    {
        var todo = new Todo
        {
            Id = Guid.CreateVersion7(),
#if (Identity)
            OwnerId = user.GetUserId(),
#endif
            Title = command.Title,
            IsComplete = false
        };

        // Insert<Todo> is a storage action: Wolverine adds the Todo and saves it, together with the
        // notification in the outbox, so open tabs only hear about the Todo once it exists.
#if (Saas)
        // Wolverine stamps the new row with the request's organisation. The webhook event is for the
        // organisation's webhooks (Integrations/Webhooks).
        var organisationId = user.GetOrganisationId();
        return (new TodoCreationResponse(todo.Id), new Insert<Todo>(todo), [
            TodoNotifications.Changed(todo.Id, organisationId.ToString()),
            WebhookEvents.Raise(organisationId, WebhookEvents.TodoCreated, new TodoWebhookData(todo.Id, todo.Title, false)),
        ]);
#elif (Identity)
        return (new TodoCreationResponse(todo.Id), new Insert<Todo>(todo), [TodoNotifications.Changed(todo.Id, todo.OwnerId)]);
#else
        return (new TodoCreationResponse(todo.Id), new Insert<Todo>(todo), [TodoNotifications.Changed(todo.Id)]);
#endif
    }
}
