namespace ApiHost.Integrations.OAuth;

// In Marten or EF Core (OAuthStore).
public interface IOAuthStore
{
    // Clients no person has connected (no grant of theirs was ever activated).
    Task<int> CountUnconnectedClientsAsync(CancellationToken cancellationToken);

    Task<OAuthClient?> FindClientAsync(Guid id, CancellationToken cancellationToken);

    Task SaveClientAsync(OAuthClient client, CancellationToken cancellationToken);

    Task<OAuthGrant?> FindGrantAsync(Guid id, CancellationToken cancellationToken);

    // Saves the grant and the code that goes with it together.
    Task SaveGrantWithCodeAsync(OAuthGrant grant, OAuthToken code, CancellationToken cancellationToken);

    Task SaveGrantAsync(OAuthGrant grant, CancellationToken cancellationToken);

    // A person's connections that clients have used, newest first, not revoked.
    Task<IReadOnlyList<OAuthGrant>> ActiveGrantsOfUserAsync(string userId, CancellationToken cancellationToken);

    Task<OAuthToken?> FindTokenByHashAsync(string hash, CancellationToken cancellationToken);

    Task SaveTokensAsync(IEnumerable<OAuthToken> tokens, CancellationToken cancellationToken);

    // Marks a code or refresh token used, once: false if it already was (two requests at the same
    // moment), so only one of them gets tokens.
    Task<bool> TryUseAsync(Guid tokenId, DateTimeOffset at, CancellationToken cancellationToken);

    // Revokes the grant and every token of it.
    Task RevokeGrantAsync(Guid grantId, DateTimeOffset at, CancellationToken cancellationToken);

    // Revokes every grant of the person, in every organisation, and their tokens.
    Task RevokeOfUserAsync(string userId, DateTimeOffset at, CancellationToken cancellationToken);

    // Deletes clients created before then that no person has ever connected (no grant was activated).
    Task DeleteUnconnectedClientsAsync(DateTimeOffset createdBefore, CancellationToken cancellationToken);

    // Deletes expired tokens, and grants created before then that were never activated (the client
    // never traded the code).
    Task PruneAsync(DateTimeOffset now, DateTimeOffset unactivatedBefore, CancellationToken cancellationToken);

    // Records when a grant's token was last used, without touching anything else.
    Task TouchGrantAsync(Guid grantId, DateTimeOffset at, CancellationToken cancellationToken);

    Task DeleteOfOrganisationAsync(Guid organisationId, CancellationToken cancellationToken);

    Task DeleteOfUserAsync(string userId, CancellationToken cancellationToken);
}
