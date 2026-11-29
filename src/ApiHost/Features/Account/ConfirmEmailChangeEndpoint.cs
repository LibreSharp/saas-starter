using ApiHost.Identity;
using ApiHost.Identity.Email;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Wolverine;
using Wolverine.Http;

namespace ApiHost.Features.Account;

public record ConfirmEmailChangeRequest(string UserId, string Email, string Token);

public class ConfirmEmailChangeRequestValidator : AbstractValidator<ConfirmEmailChangeRequest>
{
    public ConfirmEmailChangeRequestValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Token).NotEmpty();
    }
}

public static class ConfirmEmailChangeEndpoint
{
    // Opened from the link sent to the new address when a user changes their email in Settings
    // (the client's /confirm-email-change page). Needs no login: the token proves the request.
    [EnableRateLimiting(AuthRateLimiting.Policy)]
    [WolverinePost("/api/auth/confirm-email-change")]
    // The old address is told, in case someone else made the change.
    public static async Task<(Results<NoContent, ValidationProblem>, OutgoingMessages)> Post(
        ConfirmEmailChangeRequest request, UserManager<ApplicationUser> userManager, IConfiguration configuration, HttpContext httpContext)
    {
        var user = await userManager.FindByIdAsync(request.UserId);
        if (user is null)
        {
            return (IdentityResultExtensions.ValidationProblem("Token", "This confirmation link is invalid or has expired."), []);
        }

        var oldEmail = user.Email;

        // Checks the token (made for this exact address) and changes the email, which also
        // marks it confirmed. Fails if another account has taken the address in the meantime.
        var result = await userManager.ChangeEmailAsync(user, request.Email, request.Token);
        if (!result.Succeeded)
        {
            return (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.InvalidToken))
                ? IdentityResultExtensions.ValidationProblem("Token", "This confirmation link is invalid or has expired.")
                : result.ToValidationProblem(), []);
        }

        // The email is also the user name used to log in.
        result = await userManager.SetUserNameAsync(user, request.Email);
        if (!result.Succeeded)
        {
            return (result.ToValidationProblem(), []);
        }

        return (TypedResults.NoContent(), oldEmail is null
            ? []
            : [new SendSecurityNotice(user.Id, SecurityChange.EmailChanged, ClientUrl.For(configuration, httpContext), request.Email, oldEmail)]);
    }
}
