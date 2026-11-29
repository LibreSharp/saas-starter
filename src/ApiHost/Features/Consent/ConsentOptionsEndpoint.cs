using ApiHost.Analytics;
using Microsoft.Extensions.Options;
using Wolverine.Http;

namespace ApiHost.Features.Consent;

// What the client's cookie banner needs (Analytics/AnalyticsOptions.cs). GoogleTagManagerId is
// null when analytics is off: then there's no banner, since the app sets no cookies that need
// consent. Version: the cookie policy's version; a choice made under an older one is asked again.
// (Not under /api/analytics: ad blockers block addresses like that.)
public record ConsentOptionsResponse(string? GoogleTagManagerId, int Version);

public static class ConsentOptionsEndpoint
{
    [WolverineGet("/api/consent/options")]
    public static ConsentOptionsResponse Get(IOptions<AnalyticsOptions> options)
        => new(options.Value.Enabled ? options.Value.GoogleTagManagerId : null, options.Value.ConsentVersion);
}
