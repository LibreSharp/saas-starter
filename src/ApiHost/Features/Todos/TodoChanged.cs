using Wolverine.Attributes;
#if (Identity)
using ApiHost.Realtime;
using Wolverine.SignalR;
#endif

namespace ApiHost.Features.Todos;

// Pushed to browsers over SignalR (see Realtime/AppHub.cs) whenever a Todo is created or
// completed, so every open tab refreshes its list. The client matches on the stable
// "todo-changed" name (the CloudEvents "type"), not on the .NET type name.
[MessageIdentity("todo-changed")]
public record TodoChanged(Guid TodoId);

public static class TodoNotifications
{
#if (Saas)
    // A change reaches every open tab of the organisation's members and nobody else's; a reminder
    // reaches only the tabs of the member who asked for it (Realtime/RealtimeGroups.cs).
    public static object Changed(Guid todoId, string organisationId)
        => new TodoChanged(todoId).ToWebSocketGroup(RealtimeGroups.Organisation(organisationId));

    public static object Reminder(Todo todo, string userId)
        => new TodoReminder(todo.Id, todo.Title).ToWebSocketGroup(RealtimeGroups.User(userId));
#elif (Identity)
    // A notification reaches all of the owner's tabs and nobody else's (Realtime/RealtimeGroups.cs).
    public static object Changed(Guid todoId, string ownerId)
        => new TodoChanged(todoId).ToWebSocketGroup(RealtimeGroups.User(ownerId));

    public static object Reminder(Todo todo)
        => new TodoReminder(todo.Id, todo.Title).ToWebSocketGroup(RealtimeGroups.User(todo.OwnerId));
#else
    // Sent to every connected browser, by the ToSignalR() routing rule in Program.cs.
    public static object Changed(Guid todoId) => new TodoChanged(todoId);

    public static object Reminder(Todo todo) => new TodoReminder(todo.Id, todo.Title);
#endif
}
