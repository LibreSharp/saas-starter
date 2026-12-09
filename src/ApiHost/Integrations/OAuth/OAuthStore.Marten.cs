using Marten;
using JasperFx;
using Marten.Patching;

namespace ApiHost.Integrations.OAuth;

// Ordinary (not tenanted) Marten documents, tokens indexed by hash (Data/Marten/MartenPersistence.cs).
public class OAuthStore(IDocumentSession session, IDocumentStore store) : IOAuthStore
{
    public async Task<int> CountClientsAsync(CancellationToken cancellationToken)
        => await session.Query<OAuthClient>().CountAsync(cancellationToken);

    public Task<OAuthClient?> FindClientAsync(Guid id, CancellationToken cancellationToken)
        => session.LoadAsync<OAuthClient>(id, cancellationToken);

    public Task SaveClientAsync(OAuthClient client, CancellationToken cancellationToken)
    {
        session.Store(client);
        return session.SaveChangesAsync(cancellationToken);
    }

    public Task<OAuthGrant?> FindGrantAsync(Guid id, CancellationToken cancellationToken)
        => session.LoadAsync<OAuthGrant>(id, cancellationToken);

    public Task SaveGrantWithCodeAsync(OAuthGrant grant, OAuthToken code, CancellationToken cancellationToken)
    {
        session.Store(grant);
        session.Store(code);
        return session.SaveChangesAsync(cancellationToken);
    }

    public Task SaveGrantAsync(OAuthGrant grant, CancellationToken cancellationToken)
    {
        session.Store(grant);
        return session.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<OAuthGrant>> ActiveGrantsOfUserAsync(string userId, CancellationToken cancellationToken)
        => await session.Query<OAuthGrant>()
            .Where(g => g.UserId == userId && g.ActivatedAt != null && g.RevokedAt == null)
            .OrderByDescending(g => g.CreatedAt)
            .ToListAsync(cancellationToken);

    public Task<OAuthToken?> FindTokenByHashAsync(string hash, CancellationToken cancellationToken)
        => session.Query<OAuthToken>().FirstOrDefaultAsync(t => t.Hash == hash, cancellationToken);

    public Task SaveTokensAsync(IEnumerable<OAuthToken> tokens, CancellationToken cancellationToken)
    {
        session.Store(tokens.ToArray());
        return session.SaveChangesAsync(cancellationToken);
    }

    // Its own session with optimistic concurrency: of two requests that load the same token, the
    // second to save fails.
    public async Task<bool> TryUseAsync(Guid tokenId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        await using var use = store.LightweightSession();
        var token = await use.LoadAsync<OAuthToken>(tokenId, cancellationToken);
        if (token is null || token.UsedAt is not null)
        {
            return false;
        }

        token.UsedAt = at;
        use.Store(token);
        try
        {
            await use.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (ConcurrencyException)
        {
            return false;
        }
    }

    public async Task RevokeGrantAsync(Guid grantId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        await using var revoke = store.LightweightSession();
        revoke.Patch<OAuthGrant>(grantId).Set(g => g.RevokedAt, at);
        revoke.DeleteWhere<OAuthToken>(t => t.GrantId == grantId);
        await revoke.SaveChangesAsync(cancellationToken);
    }

    public async Task TouchGrantAsync(Guid grantId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        await using var touch = store.LightweightSession();
        touch.Patch<OAuthGrant>(grantId).Set(g => g.LastUsedAt, at);
        await touch.SaveChangesAsync(cancellationToken);
    }

    // Their own sessions: the OrganisationDeleted and AccountDeleted handlers delete several
    // features' data, and a handler's session can only be saved once.
    public async Task DeleteOfOrganisationAsync(Guid organisationId, CancellationToken cancellationToken)
    {
        await using var delete = store.LightweightSession();
        var grantIds = (await delete.Query<OAuthGrant>().Where(g => g.OrganisationId == organisationId).Select(g => g.Id).ToListAsync(cancellationToken)).ToArray();
        delete.DeleteWhere<OAuthToken>(t => grantIds.Contains(t.GrantId));
        delete.DeleteWhere<OAuthGrant>(g => g.OrganisationId == organisationId);
        await delete.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteOfUserAsync(string userId, CancellationToken cancellationToken)
    {
        await using var delete = store.LightweightSession();
        var grantIds = (await delete.Query<OAuthGrant>().Where(g => g.UserId == userId).Select(g => g.Id).ToListAsync(cancellationToken)).ToArray();
        delete.DeleteWhere<OAuthToken>(t => grantIds.Contains(t.GrantId));
        delete.DeleteWhere<OAuthGrant>(g => g.UserId == userId);
        await delete.SaveChangesAsync(cancellationToken);
    }
}
