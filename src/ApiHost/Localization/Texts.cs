using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;

namespace ApiHost.Localization;

// The server's texts in the reader's language: the messages the API returns, and what it writes in
// someone's name (emails, notifications). The English text is the key, so the code reads as it does
// now and English needs no file; another language is a JSON file, Locales/<language>.json, of
// "English text": "translation" pairs, which a missing entry falls back from.
//
//   Texts.T("Confirm your email address")
//   Texts.T("{0} invited you to {1}", inviter, organisation)    // {0}, {1}: kept in the translation
//
// The language is the current UI culture: the person's language for a request (from the client's
// Accept-Language header, see LocalizationSetup), and for work done later (an email, a
// notification) whatever UserLanguage.Use sets from their saved language.
public static class Texts
{
    private static readonly ConcurrentDictionary<string, IReadOnlyDictionary<string, string>> Catalogs = new(StringComparer.OrdinalIgnoreCase);

    public static string T(string english) => Translate(english) ?? english;

    public static string T(string english, params object?[] arguments)
        => string.Format(CultureInfo.CurrentCulture, Translate(english) ?? english, arguments);

    // The translation for the current language, or null (English, or not translated yet).
    private static string? Translate(string english)
    {
        var culture = CultureInfo.CurrentUICulture;
        // "pt-BR" first, then "pt".
        foreach (var name in new[] { culture.Name, culture.TwoLetterISOLanguageName })
        {
            if (Catalogs.TryGetValue(name, out var catalog) && catalog.TryGetValue(english, out var text) && !string.IsNullOrEmpty(text))
            {
                return text;
            }
        }

        return null;
    }

    // Adds a language's texts to those it has (a test, or code that has its own): a text registered
    // again replaces the earlier one.
    public static void Register(string language, IReadOnlyDictionary<string, string> texts)
        => Catalogs.AddOrUpdate(
            language,
            _ => texts,
            (_, existing) => new Dictionary<string, string>(existing, StringComparer.Ordinal).Concat(texts)
                .GroupBy(pair => pair.Key, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.Last().Value, StringComparer.Ordinal));

    public static void Clear() => Catalogs.Clear();

    // The language texts are in when nobody has chosen one: Localization:Languages' first (set at
    // startup, see LocalizationSetup).
    public static string DefaultLanguage { get; set; } = "en";

    // Reads every <language>.json in the folder.
    public static void LoadFrom(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(folder, "*.json"))
        {
            var texts = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file))
                        ?? throw new InvalidOperationException($"{file} must be a JSON object of English text to translation");
            Register(Path.GetFileNameWithoutExtension(file), texts);
        }
    }
}

// Runs code in a person's saved language, such as writing their email from a message handler, where
// no request set it.
//   using var _ = UserLanguage.Use(preferences.Language);
public static class UserLanguage
{
    public static IDisposable Use(string? language)
    {
        var previous = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        // No choice means the default language, not whatever the thread was last in (a message
        // handler can run on a thread that served someone else's request).
        var culture = Find(language) ?? Find(Texts.DefaultLanguage) ?? CultureInfo.InvariantCulture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        return new Restore(previous);
    }

    private static CultureInfo? Find(string? language)
    {
        if (string.IsNullOrWhiteSpace(language))
        {
            return null;
        }

        try
        {
            return CultureInfo.GetCultureInfo(language);
        }
        catch (CultureNotFoundException)
        {
            return null;
        }
    }

    private sealed class Restore((CultureInfo Culture, CultureInfo UiCulture) previous) : IDisposable
    {
        public void Dispose()
        {
            CultureInfo.CurrentCulture = previous.Culture;
            CultureInfo.CurrentUICulture = previous.UiCulture;
        }
    }
}
