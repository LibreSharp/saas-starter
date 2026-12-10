#if (Saas)
using ApiHost.Billing;
using ApiHost.Organisations;
using JasperFx.MultiTenancy;
using Microsoft.AspNetCore.Mvc;
#endif
#if (Identity)
using System.Security.Claims;
using ApiHost.Identity;
using ApiHost.Notifications;
using Microsoft.AspNetCore.Authorization;
#endif
using Microsoft.AspNetCore.Http.HttpResults;
using Wolverine;
using Wolverine.Http;
using Wolverine.Persistence;

namespace ApiHost.Features.Todos;

public static class RemindTodoEndpoint
{
    // Schedules a TodoReminderDue message. Local queues are durable (Program.cs), so scheduled
    // messages are stored in PostgreSQL and still fire after a restart.
#if (Saas)
    // Reminders are a plan feature (PlanFeatures.TodoReminders): without it, 402 Payment Required.
    public static Task<ProblemDetails> ValidateAsync(ClaimsPrincipal user, Entitlements entitlements, CancellationToken cancellationToken)
        => entitlements.RequireFeatureAsync(user.GetOrganisationId(), PlanFeatures.TodoReminders, cancellationToken);

    // Each reminder uses one of the plan's reminders for the month (PlanLimits.Reminders).
    // Only the request's organisation's Todos are found.
    [Authorize]
    [WolverinePost("/api/todos/{id}/remind")]
    public static async Task<(Results<Accepted<TodoReminderScheduled>, NotFound, ProblemHttpResult>, OutgoingMessages)> Post(
        [Entity] Todo todo, RemindTodo request, ClaimsPrincipal user, Entitlements entitlements, CancellationToken cancellationToken)
    {
        var organisationId = user.GetOrganisationId();
        if (!await entitlements.TryUseAsync(organisationId, PlanLimits.Reminders, 1, cancellationToken))
        {
            return (TypedResults.Problem(await entitlements.LimitReachedAsync(organisationId, PlanLimits.Reminders, cancellationToken)), []);
        }

#elif (Identity)
    [Authorize]
    [WolverinePost("/api/todos/{id}/remind")]
    public static (Results<Accepted<TodoReminderScheduled>, NotFound>, OutgoingMessages) Post(
        [Entity] Todo todo, RemindTodo request, ClaimsPrincipal user)
    {
        if (todo.OwnerId != user.GetUserId())
        {
            return (TypedResults.NotFound(), []);
        }

#else
    [WolverinePost("/api/todos/{id}/remind")]
    public static (Results<Accepted<TodoReminderScheduled>, NotFound>, OutgoingMessages) Post([Entity] Todo todo, RemindTodo request)
    {
#endif
        var delay = TimeSpan.FromMinutes(request.Minutes);
        var messages = new OutgoingMessages();
#if (Saas)
        messages.Delay(new TodoReminderDue(todo.Id, user.GetUserId()), delay);
#else
        messages.Delay(new TodoReminderDue(todo.Id), delay);
#endif
        return (TypedResults.Accepted((string?)null, new TodoReminderScheduled(DateTimeOffset.UtcNow.Add(delay))), messages);
    }
}

public static class TodoReminderDueHandler
{
#if (Saas)
    // Runs when the reminder is due. Nothing happens if the Todo was completed or deleted in the
    // meantime, the member who asked for it has left the organisation, or the organisation's plan
    // no longer includes reminders (it was downgraded); otherwise their open tabs show the reminder.
    // tenantId: the organisation the reminder was scheduled in; Wolverine keeps it on the message.
    public static async Task<OutgoingMessages> Handle(
        TodoReminderDue message, [Entity] Todo todo, IOrganisationStore organisations, Entitlements entitlements, TenantId tenantId, CancellationToken cancellationToken)
#else
    // Runs when the reminder is due. Nothing happens if the Todo was completed or deleted in
    // the meantime; otherwise the owner's open tabs show the reminder.
    public static OutgoingMessages Handle(TodoReminderDue message, [Entity] Todo todo)
#endif
    {
        // [Entity] loads the Todo named by TodoId, and skips the handler if it was deleted.
        if (todo.IsComplete)
        {
            return [];
        }

#if (Saas)
        var organisationId = Guid.Parse(tenantId.Value);
        if (await organisations.FindMembershipAsync(organisationId, message.UserId, cancellationToken) is null
            || !await entitlements.IsEnabledAsync(organisationId, PlanFeatures.TodoReminders, cancellationToken))
        {
            return [];
        }

        // The reminder in their open tabs, and a notification (listed in the header, and emailed).
        return [TodoNotifications.Reminder(todo, message.UserId), Notify(todo, message.UserId)];
#elif (Identity)
        return [TodoNotifications.Reminder(todo), Notify(todo, todo.OwnerId)];
#else
        return [TodoNotifications.Reminder(todo)];
#endif
    }
#if (Identity)

    private static SendNotification Notify(Todo todo, string userId)
        => new(userId, NotificationCategories.Reminders, $"Reminder: {todo.Title}", "You asked to be reminded about this Todo.", "/todos");
#endif
}
