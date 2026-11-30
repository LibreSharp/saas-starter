namespace ApiHost.Realtime;

// The SignalR groups each browser connection joins (AppHub.OnConnectedAsync). Send a message to
// a group with ToWebSocketGroup, so it reaches those tabs and nobody else's:
//   new TodoChanged(id).ToWebSocketGroup(RealtimeGroups.Organisation(organisationId))
public static class RealtimeGroups
{
#if (Saas)
    // Every open tab of the organisation's members. The browser reconnects when the user switches
    // organisation, so it's always the organisation in the current access token.
    public static string Organisation(string organisationId) => $"organisation:{organisationId}";

#endif
    // Every open tab of one user.
    public static string User(string userId) => $"user:{userId}";
}
