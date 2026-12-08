using ApiHost.Localization;
using JasperFx.Core;
using Microsoft.AspNetCore.Identity;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace ApiHost.Identity.Email;

// A change to how someone signs in. Each one is emailed to them, so a change they didn't make
// doesn't go unnoticed (someone else has their password, or a session left open). These are
// always sent: they aren't notifications people can turn off.
public enum SecurityChange
{
    PasswordChanged,
    PasswordReset,
    EmailChanged,
    TwoFactorTurnedOn,
    TwoFactorTurnedOff,
    TwoFactorTurnedOffByAdmin,
    RecoveryCodesReplaced,
    PasskeyAdded,
    SignInLinked,
    NewSignIn,
    PasskeyRemoved,
    SignInUnlinked,
    RecoveryCodeUsed,
    AccountLocked,
}

// Detail: the passkey's name, the provider (Google, GitHub), the new email address, the device
// ("Chrome on Windows"), the number of recovery codes left, or the minutes an account is locked for.
// To: where to send it instead of the account's email (the old address, when the email changed).
public record SendSecurityNotice(string UserId, SecurityChange Change, string ClientUrl, string? Detail = null, string? To = null);

// Wolverine finds handlers by name: the class name must end in "Handler".
public static class SecurityNoticeHandler
{
    // Retried like the other account emails (AccountEmailHandler).
    public static void Configure(HandlerChain chain)
    {
        chain.OnAnyException().ScheduleRetry(30.Seconds(), 2.Minutes(), 10.Minutes(), 1.Hours());
    }

    public static async Task Handle(
        SendSecurityNotice message, UserManager<ApplicationUser> userManager, IUserPreferencesStore preferences, IEmailSender emailSender, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(message.UserId);
        var to = message.To ?? user?.Email;
        if (user is null || to is null)
        {
            return;
        }

        using var _ = UserLanguage.Use(await RecipientLanguage.OfAsync(preferences, user.Id, cancellationToken));
        var (subject, what) = Describe(message.Change, message.Detail);
        var ifYou = message.Change switch
        {
            SecurityChange.AccountLocked => Texts.T("If this was you, wait until then, or reset your password at {0}/forgot-password.", message.ClientUrl),
            SecurityChange.RecoveryCodeUsed when message.Detail == "0" => Texts.T("If this was you, make new recovery codes in Settings at {0}/settings/security now: you have none left.", message.ClientUrl),
            _ => Texts.T("If this was you, there's nothing more to do."),
        };
        var ifNotYou = message.Change switch
        {
            SecurityChange.PasswordReset => Texts.T("If you didn't do this, contact us straight away."),
            SecurityChange.NewSignIn => Texts.T("If this wasn't you, sign that device out straight away in Settings at {0}/settings/security, change your password, and turn on two-factor authentication.", message.ClientUrl),
            SecurityChange.RecoveryCodeUsed => Texts.T("If this wasn't you, someone has your password and a recovery code: change your password and make new recovery codes in Settings at {0}/settings/security straight away, and sign out any device you don't know.", message.ClientUrl),
            SecurityChange.AccountLocked => Texts.T("If this wasn't you, someone may be trying to guess your password. Make sure it's long and not used anywhere else, and turn on two-factor authentication in Settings."),
            _ => Texts.T("If you didn't do this, reset your password straight away at {0}/forgot-password, and contact us.", message.ClientUrl),
        };
        await emailSender.SendAsync(new EmailMessage(to, subject, AccountEmailHandler.Body(what, ifYou, ifNotYou)), cancellationToken);
    }

    public static (string Subject, string What) Describe(SecurityChange change, string? detail) => change switch
    {
        SecurityChange.PasswordChanged => (Texts.T("Your password was changed"), Texts.T("The password for your account was just changed, and your other sessions were signed out.")),
        SecurityChange.PasswordReset => (Texts.T("Your password was reset"), Texts.T("The password for your account was just reset from the link we emailed, and every session was signed out.")),
        SecurityChange.EmailChanged => (Texts.T("Your email address was changed"), Texts.T("The email address for your account was just changed to {0}. You'll log in with that address from now on.", detail)),
        SecurityChange.TwoFactorTurnedOn => (Texts.T("Two-factor authentication is on"), Texts.T("Two-factor authentication was just turned on for your account: logging in with your password now needs a code from your authenticator app too.")),
        SecurityChange.TwoFactorTurnedOff => (Texts.T("Two-factor authentication was turned off"), Texts.T("Two-factor authentication was just turned off for your account: your password alone is now enough to log in.")),
        SecurityChange.TwoFactorTurnedOffByAdmin => (Texts.T("Two-factor authentication was turned off"), Texts.T("An administrator just turned off two-factor authentication for your account, usually because you lost your phone. Set it up again in Settings.")),
        SecurityChange.RecoveryCodesReplaced => (Texts.T("You have new recovery codes"), Texts.T("New two-factor recovery codes were just made for your account. The old ones no longer work.")),
        SecurityChange.PasskeyAdded => (Texts.T("A passkey was added"), Texts.T("A passkey ({0}) was just added to your account. It can be used to log in.", detail)),
        SecurityChange.SignInLinked => (Texts.T("{0} sign-in was added", detail), Texts.T("Your {0} account was just linked to your account. It can be used to log in.", detail)),
        SecurityChange.NewSignIn => (Texts.T("A new sign-in to your account"), Texts.T("Your account was just signed in to from a device it hasn't been used on before: {0}.", detail)),
        SecurityChange.PasskeyRemoved => (Texts.T("A passkey was removed"), Texts.T("A passkey ({0}) was just removed from your account. It can no longer be used to log in.", detail)),
        SecurityChange.SignInUnlinked => (Texts.T("{0} sign-in was removed", detail), Texts.T("Your {0} account was just unlinked from your account. It can no longer be used to log in.", detail)),
        SecurityChange.RecoveryCodeUsed => (Texts.T("A recovery code was used"), Texts.T("One of your two-factor recovery codes was just used instead of a code from your authenticator app. It can't be used again. Recovery codes left: {0}.", detail)),
        SecurityChange.AccountLocked => (Texts.T("Your account was locked"), Texts.T("Your account was just locked for {0} minutes, after too many wrong passwords or two-factor codes in a row.", detail)),
        _ => throw new ArgumentOutOfRangeException(nameof(change), change, message: null),
    };
}
