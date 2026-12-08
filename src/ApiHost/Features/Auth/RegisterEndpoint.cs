using ApiHost.Localization;
using ApiHost.Identity;
using ApiHost.Identity.Email;
using ApiHost.Legal;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Wolverine;
using Wolverine.Http;

namespace ApiHost.Features.Auth;

// AcceptedTermsVersion: the version of the terms and privacy policy the person ticked to accept
// at sign-up (Legal/LegalOptions.cs); needed while the app has them.
// ProductNews: whether they ticked "Send me product news" (Accounts:AskForProductNews).
public record RegisterRequest(string Email, string Password, int? AcceptedTermsVersion = null, bool ProductNews = false);

public static class RegisterEndpoint
{
    // Creates the account and emails a confirmation link; login is refused until it's opened
    // (SignIn.RequireConfirmedEmail, see IdentityJwtSetup). With Accounts:AllowRegistration set to
    // false, only invited people get accounts, and this answers 403.
    [EnableRateLimiting(AuthRateLimiting.Policy)]
    [WolverinePost("/api/auth/register")]
    public static async Task<(Results<Created, ValidationProblem, ProblemHttpResult>, OutgoingMessages)> Post(
        RegisterRequest request,
        UserManager<ApplicationUser> userManager,
        IOptionsSnapshot<AccountOptions> accountOptions,
        IOptions<LegalOptions> legalOptions,
        IUserPreferencesStore preferences,
        KnownDevices knownDevices,
        TimeProvider time,
        IConfiguration configuration,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!accountOptions.Value.AllowRegistration)
        {
            return (TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden, title: Texts.T("Registration is closed: accounts are by invitation only.")), []);
        }

        var legal = legalOptions.Value;
        if (legal.Enabled && request.AcceptedTermsVersion != legal.Version)
        {
            return (TypedResults.ValidationProblem(new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                [nameof(RegisterRequest.AcceptedTermsVersion)] = [Texts.T("Accept the terms and privacy policy to create an account.")],
            }), []);
        }

        var user = new ApplicationUser
        {
            UserName = request.Email,
            Email = request.Email
        };

        var result = await userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            return (result.ToValidationProblem(), []);
        }

        // The record of what they agreed to, and when.
        var askedForNews = accountOptions.Value.AskForProductNews;
        if (legal.Enabled || askedForNews)
        {
            var now = time.GetUtcNow();
            await preferences.UpdateAsync(user.Id, p =>
            {
                if (legal.Enabled)
                {
                    p.Terms = new TermsAcceptance(legal.Version, now);
                }

                if (askedForNews)
                {
                    p.ProductNews = new ProductNewsChoice(request.ProductNews, now);
                }
            }, cancellationToken);
        }

        // Their first sign-in from this browser isn't a "new sign-in" to warn them about.
        knownDevices.Remember(user, httpContext);

        return (TypedResults.Created(), [new SendEmailConfirmation(user.Id, ClientUrl.For(configuration, httpContext))]);
    }
}
