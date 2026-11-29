using Microsoft.Extensions.Options;

namespace ApiHost.Legal;

// The app's terms of service and privacy policy (docs/accounts.md#terms-and-privacy-policy). Off
// until TermsUrl or PrivacyUrl is set: then the footer links to them and, with accounts, people
// accept them when they sign up, and again after Version goes up.
public class LegalOptions
{
    public const string SectionName = "Legal";

    // Where the documents are: a page of this app ("/terms") or a full address
    // ("https://example.com/terms").
    public string? TermsUrl { get; set; }

    public string? PrivacyUrl { get; set; }

    // Raise this when either document changes in a way people should agree to again: everyone is
    // asked to accept the new version when they next use the app.
    public int Version { get; set; } = 1;

    public bool Enabled => !string.IsNullOrWhiteSpace(TermsUrl) || !string.IsNullOrWhiteSpace(PrivacyUrl);

    public static IEnumerable<string> Problems(LegalOptions options)
    {
        foreach (var (setting, url) in new[] { (nameof(TermsUrl), options.TermsUrl), (nameof(PrivacyUrl), options.PrivacyUrl) })
        {
            if (!string.IsNullOrWhiteSpace(url) && !IsLink(url))
            {
                yield return $"{SectionName}:{setting} must be a path such as /terms or an http(s) address, not \"{url}\".";
            }
        }

        if (options.Version < 1)
        {
            yield return $"{SectionName}:Version must be at least 1.";
        }
    }

    // A path on this site, or an absolute http(s) address: never javascript: or the like, since
    // the page puts it in a link.
    private static bool IsLink(string url)
        => (url.StartsWith('/') && !url.StartsWith("//", StringComparison.Ordinal))
           || (Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp));
}

public static class LegalSetup
{
    public static IServiceCollection AddLegal(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<LegalOptions>()
            .Bind(configuration.GetSection(LegalOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<LegalOptions>, Validator>();
        return services;
    }

    private sealed class Validator : IValidateOptions<LegalOptions>
    {
        public ValidateOptionsResult Validate(string? name, LegalOptions options)
            => LegalOptions.Problems(options).ToList() is { Count: > 0 } problems
                ? ValidateOptionsResult.Fail(problems)
                : ValidateOptionsResult.Success;
    }
}
