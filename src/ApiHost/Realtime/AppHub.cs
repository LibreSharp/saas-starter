#if (Identity)
using ApiHost.Identity;
using Microsoft.AspNetCore.Authorization;
#endif
#if (Saas)
using ApiHost.Organisations;
#endif
using Wolverine.SignalR;
using Wolverine.SignalR.Internals;

namespace ApiHost.Realtime;

// The SignalR hub browsers connect to. WolverineHub turns it into a Wolverine transport:
// messages routed with ToSignalR() (or wrapped by ToWebSocketGroup) are pushed to clients
// as CloudEvents JSON on the "ReceiveMessage" method.
#if (Identity)
[Authorize]
#endif
public class AppHub(SignalRTransport endpoint) : WolverineHub(endpoint)
{
    public const string Path = "/api/hub";
#if (Identity)

    public override async Task OnConnectedAsync()
    {
#if (Saas)
        // The organisation in the access token (the browser reconnects when it switches), for
        // changes; and the user, for their own reminders.
        await Groups.AddToGroupAsync(Context.ConnectionId, RealtimeGroups.Organisation(Context.User!.GetOrganisationId().ToString()));
        await Groups.AddToGroupAsync(Context.ConnectionId, RealtimeGroups.User(Context.User!.GetUserId()));
#else
        await Groups.AddToGroupAsync(Context.ConnectionId, RealtimeGroups.User(Context.User!.GetUserId()));
#endif
        await base.OnConnectedAsync();
    }
#endif
}
