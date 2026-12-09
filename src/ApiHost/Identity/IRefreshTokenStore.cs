namespace ApiHost.Identity;

public interface IRefreshTokenStore
{
    Task StoreAsync(RefreshToken token, CancellationToken cancellationToken);

    Task<RefreshToken?> FindByHashAsync(string tokenHash, CancellationToken cancellationToken);

    Task RevokeAsync(RefreshToken token, string? replacedByTokenHash, CancellationToken cancellationToken);

    // Ends every session of the user, and every other credential that ends with them (IEndsWithSessions).
    Task RevokeAllForUserAsync(string userId, CancellationToken cancellationToken);

    // The user's refresh tokens that are neither revoked nor expired: one per signed-in session
    // (sometimes two for a moment, after a refresh in the grace period).
    Task<IReadOnlyList<RefreshToken>> ListActiveForUserAsync(string userId, CancellationToken cancellationToken);

    // Signs out the sessions chosen: their tokens are revoked.
    Task RevokeSessionsAsync(string userId, Func<RefreshToken, bool> which, CancellationToken cancellationToken);
}

// A credential a person holds besides their sessions that must end when all their sessions do: a
// password change or reset, an admin's lock or End sessions, a stolen refresh token. Whoever took
// over the account could have made one, so it can't outlive the clean-up. A feature that issues such
// a credential registers one of these; IRefreshTokenStore.RevokeAllForUserAsync calls them all.
public interface IEndsWithSessions
{
    Task EndAsync(string userId, CancellationToken cancellationToken);
}
