using ApiHost.Data.EfCore;
using Microsoft.EntityFrameworkCore;

namespace ApiHost.Identity;

// A UserPreferences row per user, with the preferences in one jsonb column
// (Data/EfCore/AppDbContext.cs).
public class UserPreferencesStore(AppDbContext db) : IUserPreferencesStore
{
    public async Task<UserPreferences> GetAsync(string userId, CancellationToken cancellationToken)
        => (await db.UserPreferences.AsNoTracking().FirstOrDefaultAsync(p => p.Id == userId, cancellationToken))?.Preferences ?? new UserPreferences();

    public async Task<UserPreferences> UpdateAsync(string userId, Action<UserPreferences> change, CancellationToken cancellationToken)
    {
        var stored = await db.UserPreferences.FirstOrDefaultAsync(p => p.Id == userId, cancellationToken);
        if (stored is null)
        {
            stored = new StoredUserPreferences { Id = userId };
            db.UserPreferences.Add(stored);
        }

        change(stored.Preferences);
        await db.SaveChangesAsync(cancellationToken);
        return stored.Preferences;
    }

    public Task DeleteAsync(string userId, CancellationToken cancellationToken)
        => db.UserPreferences.Where(p => p.Id == userId).ExecuteDeleteAsync(cancellationToken);
}
