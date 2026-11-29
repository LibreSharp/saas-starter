using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace ApiHost.Analytics;

// Google Tag Manager, and the cookie consent that comes with it (docs/analytics.md). Off until
// GoogleTagManagerId is set: then the app asks each visitor which cookies they accept (the
// banner in the client's features/consent), and loads Tag Manager only once they've accepted
// analytics or marketing cookies. Tag Manager is the only analytics code in the app; Google
// Analytics, Datadog, Rollbar and the like are added as tags in it.
public partial class AnalyticsOptions
{
    public const string SectionName = "Analytics";

    public const string GoogleTagManagerOrigin = "https://www.googletagmanager.com";

    // The container's ID, such as GTM-ABC1234.
    public string? GoogleTagManagerId { get; set; }

    // Raise this when the cookie policy changes (a new tag that sets cookies, say): everyone is
    // asked again, since what they agreed to was the old policy.
    public int ConsentVersion { get; set; } = 1;

    // Other origins Tag Manager's tags send data to or show tracking pixels from, such as
    // https://*.google-analytics.com and https://*.google.com for Google Analytics. They're added to
    // the page's Content-Security-Policy (Security/SecurityHeaders.cs) as connect-src and img-src,
    // which otherwise block them.
    public IList<string> ConnectOrigins { get; set; } = [];

    // Other origins tags load scripts from (Tag Manager's own is always allowed). Kept apart from
    // ConnectOrigins because allowing scripts from a broad origin such as https://*.google.com
    // would let an attacker's injected script load through it.
    public IList<string> ScriptOrigins { get; set; } = [];

    public bool Enabled => !string.IsNullOrWhiteSpace(GoogleTagManagerId);

    // The origins the page needs for Tag Manager, by what it uses them for; none while it's off.
    public IReadOnlyList<string> Scripts => Enabled ? [GoogleTagManagerOrigin, .. ScriptOrigins] : [];

    public IReadOnlyList<string> Connections => Enabled ? [GoogleTagManagerOrigin, .. ConnectOrigins] : [];

    // Checked at startup, so a typo fails the deployment instead of quietly breaking the page.
    // The origins go into a header, so they must be plain origins and nothing more.
    public static IEnumerable<string> Problems(AnalyticsOptions options)
    {
        if (options.Enabled && !ContainerId().IsMatch(options.GoogleTagManagerId!))
        {
            yield return $"{SectionName}:GoogleTagManagerId must look like GTM-ABC1234.";
        }

        if (options.ConsentVersion < 1)
        {
            yield return $"{SectionName}:ConsentVersion must be at least 1.";
        }

        foreach (var (setting, origins) in new[] { (nameof(ConnectOrigins), options.ConnectOrigins), (nameof(ScriptOrigins), options.ScriptOrigins) })
        {
            foreach (var origin in origins.Where(o => !Origin().IsMatch(o)))
            {
                yield return $"{SectionName}:{setting}: \"{origin}\" isn't an https origin such as https://*.google-analytics.com.";
            }
        }
    }

    [GeneratedRegex("^GTM-[A-Z0-9]{4,12}$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ContainerId();

    [GeneratedRegex(@"^https://(\*\.)?[a-z0-9-]+(\.[a-z0-9-]+)+(:[0-9]{1,5})?$", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Origin();
}

public static class AnalyticsSetup
{
    public static IServiceCollection AddAnalytics(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AnalyticsOptions>()
            .Bind(configuration.GetSection(AnalyticsOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<AnalyticsOptions>, Validator>();
        return services;
    }

    private sealed class Validator : IValidateOptions<AnalyticsOptions>
    {
        public ValidateOptionsResult Validate(string? name, AnalyticsOptions options)
            => AnalyticsOptions.Problems(options).ToList() is { Count: > 0 } problems
                ? ValidateOptionsResult.Fail(problems)
                : ValidateOptionsResult.Success;
    }
}
