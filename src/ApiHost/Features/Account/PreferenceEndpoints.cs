using System.Security.Claims;
using ApiHost.Analytics;
using ApiHost.Identity;
using ApiHost.Legal;
using ApiHost.Localization;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using Wolverine.Http;

namespace ApiHost.Features.Account;

public record SaveConsentRequest(int Version, bool Analytics, bool Marketing);

public record SaveThemeRequest(string Theme);

public class SaveThemeRequestValidator : AbstractValidator<SaveThemeRequest>
{
    public SaveThemeRequestValidator()
    {
        RuleFor(x => x.Theme).Must(theme => Themes.All.Contains(theme, StringComparer.Ordinal))
            .WithMessage(_ => Texts.T("Theme must be one of: {0}.", string.Join(", ", Themes.All)));
    }
}

public record AcceptTermsRequest(int Version);

public record SaveProductNewsRequest(bool Subscribed);

public record SaveLanguageRequest(string? Language);

public record SaveTimeZoneRequest(string? TimeZone);

// The signed-in user's preferences (Identity/UserPreferences.cs). Give a new preference its own
// PUT, as consent has, so each one is validated on its own and two pages saving different
// preferences don't overwrite each other's.
public static class PreferenceEndpoints
{
    [Authorize]
    [WolverineGet("/api/account/preferences")]
    public static Task<UserPreferences> Get(ClaimsPrincipal user, IUserPreferencesStore store, CancellationToken cancellationToken)
        => store.GetAsync(user.GetUserId(), cancellationToken);

    // Saves their cookie choices, as a record of what they agreed to and so other devices they sign
    // in on don't ask again. The browser keeps them in a cookie as well (the client's
    // features/consent), which is all a visitor who isn't signed in has.
    [Authorize]
    [WolverinePut("/api/account/consent")]
    public static async Task<Results<Ok<CookieConsent>, ValidationProblem>> SaveConsent(
        SaveConsentRequest request,
        ClaimsPrincipal user,
        IUserPreferencesStore store,
        IOptions<AnalyticsOptions> options,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        // A page opened before the policy changed asks under the old one; that choice no longer
        // counts, so it isn't saved as if it did.
        if (request.Version != options.Value.ConsentVersion)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                [nameof(SaveConsentRequest.Version)] = [Texts.T("The cookie policy is now version {0}. Reload the page and choose again.", options.Value.ConsentVersion)],
            });
        }

        var consent = new CookieConsent(request.Version, request.Analytics, request.Marketing, time.GetUtcNow());
        await store.UpdateAsync(user.GetUserId(), preferences => preferences.Consent = consent, cancellationToken);
        return TypedResults.Ok(consent);
    }

    // Light, dark, or the device's setting. The browser keeps it too, so pages show it before the
    // app has loaded (the client's lib/theme.ts).
    [Authorize]
    [WolverinePut("/api/account/theme")]
    public static async Task<UserPreferences> SaveTheme(
        SaveThemeRequest request, ClaimsPrincipal user, IUserPreferencesStore store, CancellationToken cancellationToken)
        => await store.UpdateAsync(user.GetUserId(), preferences => preferences.Theme = request.Theme, cancellationToken);

    // Records that they accepted the current terms and privacy policy (Legal/LegalOptions.cs):
    // people who signed up with Google or GitHub, were invited, or accepted an older version are
    // asked after signing in.
    [Authorize]
    [WolverinePut("/api/account/terms")]
    public static async Task<Results<Ok<TermsAcceptance>, ValidationProblem>> AcceptTerms(
        AcceptTermsRequest request,
        ClaimsPrincipal user,
        IUserPreferencesStore store,
        IOptions<LegalOptions> options,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        if (request.Version != options.Value.Version)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                [nameof(AcceptTermsRequest.Version)] = [Texts.T("The terms are now version {0}. Reload the page to see them.", options.Value.Version)],
            });
        }

        var accepted = new TermsAcceptance(request.Version, time.GetUtcNow());
        await store.UpdateAsync(user.GetUserId(), preferences => preferences.Terms = accepted, cancellationToken);
        return TypedResults.Ok(accepted);
    }

    // Product news on or off (Settings → Preferences), with when they chose, as a record of their
    // consent.
    [Authorize]
    [WolverinePut("/api/account/product-news")]
    public static async Task<Ok<ProductNewsChoice>> SaveProductNews(
        SaveProductNewsRequest request, ClaimsPrincipal user, IUserPreferencesStore store, TimeProvider time, CancellationToken cancellationToken)
    {
        var choice = new ProductNewsChoice(request.Subscribed, time.GetUtcNow());
        await store.UpdateAsync(user.GetUserId(), preferences => preferences.ProductNews = choice, cancellationToken);
        return TypedResults.Ok(choice);
    }

    // The language of the interface and of what the server writes for them, such as emails. Null
    // goes back to the default. It must be one of Localization:Languages.
    [Authorize]
    [WolverinePut("/api/account/language")]
    public static async Task<Results<Ok<UserPreferences>, ValidationProblem>> SaveLanguage(
        SaveLanguageRequest request,
        ClaimsPrincipal user,
        IUserPreferencesStore store,
        IOptions<LocalizationOptions> options,
        CancellationToken cancellationToken)
    {
        if (request.Language is not null && !options.Value.Supports(request.Language))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                [nameof(SaveLanguageRequest.Language)] = [Texts.T("Language must be one of: {0}.", string.Join(", ", options.Value.Available))],
            });
        }

        var language = request.Language is null ? null : options.Value.Available.First(l => string.Equals(l, request.Language, StringComparison.OrdinalIgnoreCase));
        return TypedResults.Ok(await store.UpdateAsync(user.GetUserId(), preferences => preferences.Language = language, cancellationToken));
    }

    // Their time zone, saved by the client from the browser's, and changeable in Settings.
    [Authorize]
    [WolverinePut("/api/account/time-zone")]
    public static async Task<Results<Ok<UserPreferences>, ValidationProblem>> SaveTimeZone(
        SaveTimeZoneRequest request, ClaimsPrincipal user, IUserPreferencesStore store, CancellationToken cancellationToken)
    {
        if (request.TimeZone is not null && (request.TimeZone.Length > 64 || !TimeZoneInfo.TryFindSystemTimeZoneById(request.TimeZone, out _)))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                [nameof(SaveTimeZoneRequest.TimeZone)] = [Texts.T("That time zone isn't known.")],
            });
        }

        return TypedResults.Ok(await store.UpdateAsync(user.GetUserId(), preferences => preferences.TimeZone = request.TimeZone, cancellationToken));
    }
}
