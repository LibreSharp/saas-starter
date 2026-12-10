#if (Identity)
using System.Security.Claims;
using ApiHost.Identity;
using Microsoft.AspNetCore.Authorization;
#endif
using Wolverine;
using Wolverine.Http;
using Wolverine.Persistence;

namespace ApiHost.Features.Todos;

public static class CompleteTodoEndpoint
{
    // [Entity] loads the Todo with the {id} route value and answers 404 if it doesn't exist, so
    // the method only decides what happens.
#if (Saas)
    // The DbContext only sees the request's organisation, so another organisation's Todo is a
    // 404 like any missing one.
    [Authorize]
    [WolverinePost("/api/todos/{id}/complete")]
    public static (IResult, OutgoingMessages) Post([Entity] Todo todo)
    {
#elif (Identity)
    [Authorize]
    [WolverinePost("/api/todos/{id}/complete")]
    public static (IResult, OutgoingMessages) Post([Entity] Todo todo, ClaimsPrincipal user)
    {
        // Another user's todo is reported as missing, so ids can't be probed for existence.
        if (todo.OwnerId != user.GetUserId())
        {
            return (Results.NotFound(), []);
        }

#else
    [WolverinePost("/api/todos/{id}/complete")]
    public static (IResult, OutgoingMessages) Post([Entity] Todo todo)
    {
#endif
        // Completing twice is a no-op, so the message is only sent once.
        if (todo.IsComplete)
        {
            return (Results.NoContent(), []);
        }

        todo.IsComplete = true;

        // Cascaded message: Wolverine saves it to the outbox in the same transaction as
        // the change above (AutoApplyTransactions), then TodoCompletedHandler runs it.
#if (Identity && !Saas)
        return (Results.NoContent(), [new TodoCompleted(todo.Id, todo.Title, todo.OwnerId)]);
#else
        return (Results.NoContent(), [new TodoCompleted(todo.Id, todo.Title)]);
#endif
    }
}
