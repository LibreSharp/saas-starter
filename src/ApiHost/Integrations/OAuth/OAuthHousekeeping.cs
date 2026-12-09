using ApiHost.Identity;
using Microsoft.Extensions.Options;

namespace ApiHost.Integrations.OAuth;

// A person's connections end with all their sessions: a password change or reset, an admin's lock or
// End sessions, a stolen refresh token. Whoever took over the account could have connected an
// assistant, and it mustn't keep working after the owner gets the account back.
public class OAuthConnectionsEndWithSessions(IOAuthStore store, TimeProvider clock) : IEndsWithSessions
{
    public Task EndAsync(string userId, CancellationToken cancellationToken)
        => store.RevokeOfUserAsync(userId, clock.GetUtcNow(), cancellationToken);
}

// Every OAuthOptions.PruneIntervalMinutes, as OpenIddict's pruning job does: deletes expired tokens,
// approvals a client never completed, and clients nobody ever connected. Without it every refresh adds
// rows for good, and clients that registered themselves would fill OAuthOptions.MaxUnconnectedClients for good.
public class OAuthPruning(IServiceScopeFactory scopes, IOptions<OAuthOptions> options, TimeProvider clock, ILogger<OAuthPruning> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(options.Value.PruneIntervalMinutes), clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await PruneAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // The next run tries again; nothing depends on this one.
                logger.LogWarning(exception, "Pruning OAuth tokens and clients failed");
            }
        }
    }

    public async Task PruneAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IOAuthStore>();
        var now = clock.GetUtcNow();
        var unconnected = now.AddHours(-options.Value.UnconnectedLifetimeHours);
        await store.PruneAsync(now, unconnected, cancellationToken);
        await store.DeleteUnconnectedClientsAsync(unconnected, cancellationToken);
    }
}
