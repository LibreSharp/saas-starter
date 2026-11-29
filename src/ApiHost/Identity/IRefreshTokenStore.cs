namespace ApiHost.Identity;

public interface IRefreshTokenStore
{
    Task StoreAsync(RefreshToken token, CancellationToken cancellationToken);

    Task<RefreshToken?> FindByHashAsync(string tokenHash, CancellationToken cancellationToken);

    Task RevokeAsync(RefreshToken token, string? replacedByTokenHash, CancellationToken cancellationToken);

    Task RevokeAllForUserAsync(string userId, CancellationToken cancellationToken);

    // The user's refresh tokens that are neither revoked nor expired: one per signed-in session
    // (sometimes two for a moment, after a refresh in the grace period).
    Task<IReadOnlyList<RefreshToken>> ListActiveForUserAsync(string userId, CancellationToken cancellationToken);

    // Signs out the sessions chosen: their tokens are revoked.
    Task RevokeSessionsAsync(string userId, Func<RefreshToken, bool> which, CancellationToken cancellationToken);
}
