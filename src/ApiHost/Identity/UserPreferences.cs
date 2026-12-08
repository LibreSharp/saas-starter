using ApiHost.DataExport;

namespace ApiHost.Identity;

// A user's preferences: one record per user, separate from their account (ApplicationUser), so
// signing in and refreshing tokens never load it and it can grow without widening the users
// table. Add a property for each new preference, with a default for people who never set it.
// It's stored as JSON (a Marten document, or a jsonb column with EF Core), so a new property
// needs no migration. Keep old properties readable: rename one only with a fallback, or
// preferences people saved under the old name are lost.
//
// Settings that belong to one feature stay with that feature, such as which notifications are
// emailed (Notifications/NotificationPreferences).
public class UserPreferences
{
    // Which optional cookies they accept (Features/Account/PreferenceEndpoints.cs), or null until
    // they choose while signed in.
    public CookieConsent? Consent { get; set; }

    // "system" (follow the device's setting), "light" or "dark"; null until they choose.
    public string? Theme { get; set; }

    // The version of the terms and privacy policy they accepted (Legal/LegalOptions.cs), and when;
    // null if they haven't accepted any.
    public TermsAcceptance? Terms { get; set; }

    // Whether they want emails about the product (news, new features, offers), and when they
    // chose: an unticked box at sign-up, and a switch in Settings (Accounts:AskForProductNews).
    // Null if they were never asked (they signed up with Google or GitHub, or were invited), which
    // counts as no. Send product news only to people with Subscribed true.
    public ProductNewsChoice? ProductNews { get; set; }

    // The language they chose for the interface and for what the server writes in their name
    // (emails, notifications), one of Localization:Languages; null until they choose, which is the
    // default language. Use UserLanguage.Use(preferences.Language) when writing for them.
    public string? Language { get; set; }

    // Their time zone, an IANA id such as "Asia/Bangkok", which the client saves from the browser
    // until they choose one; null if never saved, which counts as UTC. Use it for what depends on
    // their day: daily limits, reminders at "9am", the times in emails (see TimeZoneFor).
    public string? TimeZone { get; set; }

    // Their time zone, or UTC when they have none (or the server doesn't know the id).
    public TimeZoneInfo TimeZoneFor()
        => !string.IsNullOrWhiteSpace(TimeZone) && TimeZoneInfo.TryFindSystemTimeZoneById(TimeZone, out var zone) ? zone : TimeZoneInfo.Utc;
}

public record TermsAcceptance(int Version, DateTimeOffset AcceptedAt);

public record ProductNewsChoice(bool Subscribed, DateTimeOffset ChosenAt);

public static class Themes
{
    public const string System = "system";

    public static readonly IReadOnlyList<string> All = [System, "light", "dark"];
}

// Which optional cookies someone accepts (Analytics/AnalyticsOptions.cs), under the cookie
// policy's version Version, and when they chose. Necessary cookies need no consent, so aren't here.
public record CookieConsent(int Version, bool Analytics, bool Marketing, DateTimeOffset GivenAt);

// How UserPreferences is stored: Id is the user's id.
public class StoredUserPreferences
{
    public string Id { get; set; } = string.Empty;

    public UserPreferences Preferences { get; set; } = new();
}

// In Marten or EF Core (UserPreferencesStore).
public interface IUserPreferencesStore
{
    // Their preferences, or the defaults if they've never saved any.
    Task<UserPreferences> GetAsync(string userId, CancellationToken cancellationToken);

    // Loads their preferences, applies change, and saves them.
    Task<UserPreferences> UpdateAsync(string userId, Action<UserPreferences> change, CancellationToken cancellationToken);

    Task DeleteAsync(string userId, CancellationToken cancellationToken);
}

// Their preferences, in "Download your data".
public class PreferencesPersonalData(IUserPreferencesStore store) : IPersonalDataSource
{
    public string Section => "preferences";

    public async Task<object?> ExportAsync(string userId, CancellationToken cancellationToken)
        => await store.GetAsync(userId, cancellationToken);
}

// A deleted account's preferences go with it.
public static class DeletePreferencesOfDeletedAccountHandler
{
    public static Task Handle(AccountDeleted message, IUserPreferencesStore store, CancellationToken cancellationToken)
        => store.DeleteAsync(message.UserId, cancellationToken);
}
