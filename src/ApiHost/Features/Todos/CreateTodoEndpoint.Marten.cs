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
using Wolverine.Marten;

namespace ApiHost.Features.Todos;

public static class CreateTodoEndpoint
{
    // Event sourcing: a new Todo is a new event stream that starts with TodoCreated.
    // The inline snapshot projection (MartenPersistence) writes the Todo document
    // that GET /api/todos reads, in the same transaction. The TodoChanged notification
    // goes through the outbox, so open tabs only hear about the Todo once it is saved.
#if (Saas)
    // Plan limits: a new Todo needs room in the organisation's OpenTodos limit, or the request gets
    // 402 Payment Required. Wolverine runs a Validate method ahead of the endpoint, and stops there
    // when it returns a problem.
    public static Task<ProblemDetails> ValidateAsync(ClaimsPrincipal user, Entitlements entitlements, CancellationToken cancellationToken)
        => entitlements.RequireRoomAsync(user.GetOrganisationId(), PlanLimits.OpenTodos, 1, cancellationToken);

    // The stream belongs to the request's organisation: Wolverine opens the session for it.
    [Authorize]
    [WolverinePost("/api/todos")]
    public static (TodoCreationResponse, IStartStream, OutgoingMessages) Post(CreateTodo command, ClaimsPrincipal user)
    {
        var id = Guid.CreateVersion7();
        var organisationId = user.GetOrganisationId();
        return (
            new TodoCreationResponse(id),
            MartenOps.StartStream<Todo>(id, new TodoCreated(command.Title, user.GetUserId())),
            [
                TodoNotifications.Changed(id, organisationId.ToString()),
                // For the organisation's webhooks (Integrations/Webhooks).
                WebhookEvents.Raise(organisationId, WebhookEvents.TodoCreated, new TodoWebhookData(id, command.Title, false)),
            ]);
    }
#elif (Identity)
    [Authorize]
    [WolverinePost("/api/todos")]
    public static (TodoCreationResponse, IStartStream, OutgoingMessages) Post(CreateTodo command, ClaimsPrincipal user)
    {
        var id = Guid.CreateVersion7();
        var ownerId = user.GetUserId();
        return (
            new TodoCreationResponse(id),
            MartenOps.StartStream<Todo>(id, new TodoCreated(command.Title, ownerId)),
            [TodoNotifications.Changed(id, ownerId)]);
    }
#else
    [WolverinePost("/api/todos")]
    public static (TodoCreationResponse, IStartStream, OutgoingMessages) Post(CreateTodo command)
    {
        var id = Guid.CreateVersion7();
        return (
            new TodoCreationResponse(id),
            MartenOps.StartStream<Todo>(id, new TodoCreated(command.Title)),
            [TodoNotifications.Changed(id)]);
    }
#endif
}
