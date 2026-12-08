using ApiHost.Localization;
using JasperFx.Core;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace ApiHost.Identity.Email;

// Requests for account emails. Endpoints return them as cascaded messages, and Wolverine keeps
// them in its durable inbox (UseDurableLocalQueues in Program.cs), so an email isn't lost if the
// app restarts or the mail server is down. ClientUrl is where the React app is served (see
// ClientUrl.cs); the links in the emails open its pages.
public record SendEmailConfirmation(string UserId, string ClientUrl);

public record SendPasswordReset(string UserId, string ClientUrl);

public record SendEmailChangeConfirmation(string UserId, string NewEmail, string ClientUrl);

// InvitedBy is the inviting admin's name or email, shown in the email.
public record SendInvitation(string UserId, string InvitedBy, string ClientUrl);

// Sends the emails. Each handler creates the one-time token itself, when it runs, so no token is
// ever stored in the message tables. Tokens are checked by the endpoints the links lead to
// (ConfirmEmailEndpoint, ResetPasswordEndpoint, ConfirmEmailChangeEndpoint,
// AcceptInvitationEndpoint).
// Wolverine finds handlers by name: the class name must end in "Handler".
public static class AccountEmailHandler
{
    // When sending fails (for example, the mail server is unreachable), try again later. After
    // the last retry, Wolverine moves the message to its dead letter queue (wolverine_dead_letters).
    public static void Configure(HandlerChain chain)
    {
        chain.OnAnyException().ScheduleRetry(30.Seconds(), 2.Minutes(), 10.Minutes(), 1.Hours());
    }

    public static async Task Handle(
        SendEmailConfirmation message, UserManager<ApplicationUser> userManager, IUserPreferencesStore preferences, IEmailSender emailSender, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(message.UserId);
        if (user?.Email is null || user.EmailConfirmed)
        {
            return;
        }

        using var _ = UserLanguage.Use(await RecipientLanguage.OfAsync(preferences, user.Id, cancellationToken));
        var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
        var link = Link(message.ClientUrl, "confirm-email", ("userId", user.Id), ("token", token));
        await emailSender.SendAsync(new EmailMessage(user.Email, Texts.T("Confirm your email address"), Body(
            Texts.T("Welcome! To confirm your email address and start using your account, open:"),
            link,
            Texts.T("The link expires in a day. If you didn't create an account, you can ignore this email."))), cancellationToken);
    }

    public static async Task Handle(
        SendPasswordReset message, UserManager<ApplicationUser> userManager, IUserPreferencesStore preferences, IEmailSender emailSender, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(message.UserId);
        if (user?.Email is null)
        {
            return;
        }

        using var _ = UserLanguage.Use(await RecipientLanguage.OfAsync(preferences, user.Id, cancellationToken));
        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var link = Link(message.ClientUrl, "reset-password", ("email", user.Email), ("token", token));
        await emailSender.SendAsync(new EmailMessage(user.Email, Texts.T("Reset your password"), Body(
            Texts.T("Someone asked to reset the password for this account. To choose a new password, open:"),
            link,
            Texts.T("The link expires in an hour. If you didn't ask for this, you can ignore this email."))), cancellationToken);
    }

    // Sent to the new address: the email changes only when its owner opens the link.
    public static async Task Handle(
        SendEmailChangeConfirmation message, UserManager<ApplicationUser> userManager, IUserPreferencesStore preferences, IEmailSender emailSender, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(message.UserId);
        if (user is null)
        {
            return;
        }

        using var _ = UserLanguage.Use(await RecipientLanguage.OfAsync(preferences, user.Id, cancellationToken));
        var token = await userManager.GenerateChangeEmailTokenAsync(user, message.NewEmail);
        var link = Link(message.ClientUrl, "confirm-email-change", ("userId", user.Id), ("email", message.NewEmail), ("token", token));
        await emailSender.SendAsync(new EmailMessage(message.NewEmail, Texts.T("Confirm your new email address"), Body(
            Texts.T("To use this email address for your account, open:"),
            link,
            Texts.T("The link expires in a day. If you didn't ask for this, you can ignore this email."))), cancellationToken);
    }

    // An account an admin created, with no password yet: the link lets the person choose one.
    public static async Task Handle(
        SendInvitation message, UserManager<ApplicationUser> userManager, IUserPreferencesStore preferences, IEmailSender emailSender, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(message.UserId);
        if (user?.Email is null || await userManager.HasPasswordAsync(user))
        {
            return;
        }

        using var _ = UserLanguage.Use(await RecipientLanguage.OfAsync(preferences, user.Id, cancellationToken));
        var token = await userManager.GenerateUserTokenAsync(user, TokenProviders.Invitation, TokenProviders.AcceptInvitationPurpose);
        var link = Link(message.ClientUrl, "accept-invitation", ("userId", user.Id), ("email", user.Email), ("token", token));
        await emailSender.SendAsync(new EmailMessage(user.Email, Texts.T("You're invited"), Body(
            Texts.T("{0} has invited you to create an account. To choose your password, open:", message.InvitedBy),
            link,
            Texts.T("The link expires in a week. If you weren't expecting this, you can ignore this email."))), cancellationToken);
    }

    // An email's paragraphs, each its own translatable text (so a translation never has to carry a
    // link), one blank line apart.
    public static string Body(params string[] paragraphs) => string.Join("\n\n", paragraphs);

    private static string Link(string clientUrl, string page, params (string Name, string Value)[] query)
        => QueryHelpers.AddQueryString($"{clientUrl}/{page}",
            query.ToDictionary(q => q.Name, q => (string?)q.Value, StringComparer.Ordinal));
}
