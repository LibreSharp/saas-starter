namespace ApiHost.Identity;

// Writes for someone in their own language: a handler that sends an email or notification runs
// outside any request, so it asks for the recipient's saved language (UserPreferences.Language), or
// null if they have none or aren't a user, which UserLanguage.Use turns into the default one.
//   using var _ = UserLanguage.Use(await RecipientLanguage.OfAsync(preferences, user.Id, cancellationToken));
//   ... Texts.T("Confirm your email address") ...
// (Use is called by the handler itself: a language set inside an awaited method is gone when it returns.)
public static class RecipientLanguage
{
    public static async Task<string?> OfAsync(IUserPreferencesStore store, string? userId, CancellationToken cancellationToken)
        => userId is null ? null : (await store.GetAsync(userId, cancellationToken)).Language;
}
