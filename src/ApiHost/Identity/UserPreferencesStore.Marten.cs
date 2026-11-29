using Marten;

namespace ApiHost.Identity;

// A StoredUserPreferences document per user (Data/Marten/MartenPersistence.cs).
public class UserPreferencesStore(IDocumentSession session, IDocumentStore store) : IUserPreferencesStore
{
    public async Task<UserPreferences> GetAsync(string userId, CancellationToken cancellationToken)
        => (await session.LoadAsync<StoredUserPreferences>(userId, cancellationToken))?.Preferences ?? new UserPreferences();

    public async Task<UserPreferences> UpdateAsync(string userId, Action<UserPreferences> change, CancellationToken cancellationToken)
    {
        var stored = await session.LoadAsync<StoredUserPreferences>(userId, cancellationToken) ?? new StoredUserPreferences { Id = userId };
        change(stored.Preferences);
        session.Store(stored);
        await session.SaveChangesAsync(cancellationToken);
        return stored.Preferences;
    }

    // In a session of its own: AccountDeleted's handlers share one session and transaction
    // (Storage/DeleteStoredFiles.cs), which this mustn't save in the middle of.
    public async Task DeleteAsync(string userId, CancellationToken cancellationToken)
    {
        await using var delete = store.LightweightSession();
        delete.Delete<StoredUserPreferences>(userId);
        await delete.SaveChangesAsync(cancellationToken);
    }
}
