namespace ApiHost.Localization;

// The languages the app's own texts (emails, notifications, messages from the API) are available in.
// Keep it in step with the client's resource files (src/Client/src/locales and lib/i18n.ts), since
// the person's choice in the client is saved here and used for what the server writes in their
// name. English is always there and is the fallback: see docs/how-to/add-a-language.md.
public class LocalizationOptions
{
    public const string SectionName = "Localization";

    // Language codes such as "th" or "pt-BR"; the first is the default. English alone if none are set.
    // (Empty by default, since a default value in an array would stay in front of the ones in
    // appsettings.json.)
    public string[] Languages { get; set; } = [];

    // The languages, English alone if none are set.
    public IReadOnlyList<string> Available => Languages.Length > 0 ? [.. Languages.Distinct(StringComparer.OrdinalIgnoreCase)] : ["en"];

    public string DefaultLanguage => Available[0];

    public bool Supports(string? language)
        => !string.IsNullOrWhiteSpace(language) && Available.Contains(language, StringComparer.OrdinalIgnoreCase);
}
