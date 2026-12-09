using ApiHost.Data.EfCore;
using Microsoft.EntityFrameworkCore;

namespace ApiHost.Integrations.OAuth;

// Ordinary (not tenanted) tables (Data/EfCore/AppDbContext.cs), tokens with a unique index on the hash.
public class OAuthStore(AppDbContext db) : IOAuthStore
{
    public Task<int> CountUnconnectedClientsAsync(CancellationToken cancellationToken)
        => db.OAuthClients.CountAsync(c => !db.OAuthGrants.Any(g => g.ClientId == c.Id && g.ActivatedAt != null), cancellationToken);

    public Task<OAuthClient?> FindClientAsync(Guid id, CancellationToken cancellationToken)
        => db.OAuthClients.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public Task SaveClientAsync(OAuthClient client, CancellationToken cancellationToken)
    {
        db.OAuthClients.Add(client);
        return db.SaveChangesAsync(cancellationToken);
    }

    public Task<OAuthGrant?> FindGrantAsync(Guid id, CancellationToken cancellationToken)
        => db.OAuthGrants.FirstOrDefaultAsync(g => g.Id == id, cancellationToken);

    public Task SaveGrantWithCodeAsync(OAuthGrant grant, OAuthToken code, CancellationToken cancellationToken)
    {
        db.OAuthGrants.Add(grant);
        db.OAuthTokens.Add(code);
        return db.SaveChangesAsync(cancellationToken);
    }

    public Task SaveGrantAsync(OAuthGrant grant, CancellationToken cancellationToken)
    {
        if (db.Entry(grant).State == EntityState.Detached)
        {
            db.OAuthGrants.Update(grant);
        }

        return db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<OAuthGrant>> ActiveGrantsOfUserAsync(string userId, CancellationToken cancellationToken)
        => await db.OAuthGrants.AsNoTracking()
            .Where(g => g.UserId == userId && g.ActivatedAt != null && g.RevokedAt == null)
            .OrderByDescending(g => g.CreatedAt)
            .ToListAsync(cancellationToken);

    public Task<OAuthToken?> FindTokenByHashAsync(string hash, CancellationToken cancellationToken)
        => db.OAuthTokens.AsNoTracking().FirstOrDefaultAsync(t => t.Hash == hash, cancellationToken);

    public Task SaveTokensAsync(IEnumerable<OAuthToken> tokens, CancellationToken cancellationToken)
    {
        db.OAuthTokens.AddRange(tokens);
        return db.SaveChangesAsync(cancellationToken);
    }

    // One UPDATE that only matches a token not used yet: of two requests, one changes a row.
    public async Task<bool> TryUseAsync(Guid tokenId, DateTimeOffset at, CancellationToken cancellationToken)
        => await db.OAuthTokens.Where(t => t.Id == tokenId && t.UsedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAt, at), cancellationToken) == 1;

    public async Task RevokeGrantAsync(Guid grantId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        await db.OAuthGrants.Where(g => g.Id == grantId).ExecuteUpdateAsync(s => s.SetProperty(g => g.RevokedAt, at), cancellationToken);
        await db.OAuthTokens.Where(t => t.GrantId == grantId).ExecuteDeleteAsync(cancellationToken);
    }

    public async Task RevokeOfUserAsync(string userId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        await db.OAuthGrants.Where(g => g.UserId == userId && g.RevokedAt == null).ExecuteUpdateAsync(s => s.SetProperty(g => g.RevokedAt, at), cancellationToken);
        await db.OAuthTokens.Where(t => db.OAuthGrants.Any(g => g.Id == t.GrantId && g.UserId == userId)).ExecuteDeleteAsync(cancellationToken);
    }

    public Task DeleteUnconnectedClientsAsync(DateTimeOffset createdBefore, CancellationToken cancellationToken)
        => db.OAuthClients
            .Where(c => c.CreatedAt < createdBefore && !db.OAuthGrants.Any(g => g.ClientId == c.Id && g.ActivatedAt != null))
            .ExecuteDeleteAsync(cancellationToken);

    public async Task PruneAsync(DateTimeOffset now, DateTimeOffset unactivatedBefore, CancellationToken cancellationToken)
    {
        await db.OAuthTokens.Where(t => t.ExpiresAt <= now).ExecuteDeleteAsync(cancellationToken);
        await db.OAuthTokens.Where(t => db.OAuthGrants.Any(g => g.Id == t.GrantId && g.ActivatedAt == null && g.CreatedAt < unactivatedBefore)).ExecuteDeleteAsync(cancellationToken);
        await db.OAuthGrants.Where(g => g.ActivatedAt == null && g.CreatedAt < unactivatedBefore).ExecuteDeleteAsync(cancellationToken);
    }

    public Task TouchGrantAsync(Guid grantId, DateTimeOffset at, CancellationToken cancellationToken)
        => db.OAuthGrants.Where(g => g.Id == grantId).ExecuteUpdateAsync(s => s.SetProperty(g => g.LastUsedAt, at), cancellationToken);

    public async Task DeleteOfOrganisationAsync(Guid organisationId, CancellationToken cancellationToken)
    {
        await db.OAuthTokens.Where(t => db.OAuthGrants.Any(g => g.Id == t.GrantId && g.OrganisationId == organisationId)).ExecuteDeleteAsync(cancellationToken);
        await db.OAuthGrants.Where(g => g.OrganisationId == organisationId).ExecuteDeleteAsync(cancellationToken);
    }

    public async Task DeleteOfUserAsync(string userId, CancellationToken cancellationToken)
    {
        await db.OAuthTokens.Where(t => db.OAuthGrants.Any(g => g.Id == t.GrantId && g.UserId == userId)).ExecuteDeleteAsync(cancellationToken);
        await db.OAuthGrants.Where(g => g.UserId == userId).ExecuteDeleteAsync(cancellationToken);
    }
}
