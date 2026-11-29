using ApiHost.Legal;
using Microsoft.Extensions.Options;
using Wolverine.Http;

namespace ApiHost.Features.Legal;

// The terms and privacy policy for the footer's links and, with accounts, for accepting them
// (Legal/LegalOptions.cs). Both are null when none are set.
public record LegalOptionsResponse(string? TermsUrl, string? PrivacyUrl, int Version);

public static class LegalOptionsEndpoint
{
    [WolverineGet("/api/legal/options")]
    public static LegalOptionsResponse Get(IOptions<LegalOptions> options)
        => new(Blank(options.Value.TermsUrl), Blank(options.Value.PrivacyUrl), options.Value.Version);

    private static string? Blank(string? url) => string.IsNullOrWhiteSpace(url) ? null : url;
}
