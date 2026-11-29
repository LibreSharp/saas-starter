using ApiHost.Identity;
using ApiHost.Pictures;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Wolverine.Http;

namespace ApiHost.Features.Auth;

public record ExternalProvider(string Name, string DisplayName);

// What the login and registration pages should offer: open registration, and the external
// sign-in providers that are configured (see External/ExternalProviders.cs).
// Gravatar: show people's Gravatar when they haven't uploaded a picture (Pictures:Gravatar).
// ProductNews: ask at sign-up and in Settings whether they want product news (Accounts:AskForProductNews).
public record AuthOptionsResponse(bool AllowRegistration, IReadOnlyList<ExternalProvider> ExternalProviders, bool Gravatar, bool ProductNews);

public static class AuthOptionsEndpoint
{
    [WolverineGet("/api/auth/options")]
    public static async Task<AuthOptionsResponse> Get(
        IOptionsSnapshot<AccountOptions> accountOptions, IOptionsSnapshot<PictureOptions> pictureOptions, SignInManager<ApplicationUser> signInManager)
    {
        var schemes = await signInManager.GetExternalAuthenticationSchemesAsync();
        return new AuthOptionsResponse(
            accountOptions.Value.AllowRegistration,
            [.. schemes.Select(s => new ExternalProvider(s.Name, s.DisplayName ?? s.Name))],
            pictureOptions.Value.Gravatar,
            accountOptions.Value.AskForProductNews);
    }
}
