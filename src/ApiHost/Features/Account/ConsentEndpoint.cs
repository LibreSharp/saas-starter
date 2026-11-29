using System.Security.Claims;
using ApiHost.Analytics;
using ApiHost.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Wolverine.Http;

namespace ApiHost.Features.Account;

// Which optional cookies someone accepts (Analytics/AnalyticsOptions.cs), under the cookie
// policy's version Version, and when they chose. Necessary cookies need no consent, so aren't here.
public record CookieConsent(int Version, bool Analytics, bool Marketing, DateTimeOffset GivenAt)
{
    public static CookieConsent? Of(ApplicationUser user)
        => user is { ConsentVersion: { } version, ConsentGivenAt: { } givenAt }
            ? new CookieConsent(version, user.ConsentAnalytics, user.ConsentMarketing, givenAt)
            : null;
}

public record SaveConsentRequest(int Version, bool Analytics, bool Marketing);

public static class ConsentEndpoint
{
    // Saves a signed-in person's cookie choices with their account, as a record of what they agreed
    // to and so other devices they sign in on don't ask again. The browser keeps them in a cookie
    // as well (the client's features/consent), which is all a visitor who isn't signed in has.
    [Authorize]
    [WolverinePut("/api/account/consent")]
    public static async Task<Results<Ok<CookieConsent>, ValidationProblem, UnauthorizedHttpResult>> Put(
        SaveConsentRequest request,
        ClaimsPrincipal principal,
        UserManager<ApplicationUser> userManager,
        IOptions<AnalyticsOptions> options,
        TimeProvider time)
    {
        // A page opened before the policy changed asks under the old one; that choice no longer
        // counts, so it isn't saved as if it did.
        if (request.Version != options.Value.ConsentVersion)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                [nameof(SaveConsentRequest.Version)] = [$"The cookie policy is now version {options.Value.ConsentVersion}. Reload the page and choose again."],
            });
        }

        var user = await userManager.FindByIdAsync(principal.GetUserId());
        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        user.ConsentVersion = request.Version;
        user.ConsentAnalytics = request.Analytics;
        user.ConsentMarketing = request.Marketing;
        user.ConsentGivenAt = time.GetUtcNow();
        var result = await userManager.UpdateAsync(user);
        return result.Succeeded ? TypedResults.Ok(CookieConsent.Of(user)!) : result.ToValidationProblem();
    }
}
