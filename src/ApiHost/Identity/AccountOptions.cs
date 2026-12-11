namespace ApiHost.Identity;

// The "Accounts" configuration section.
public class AccountOptions
{
    public const string SectionName = "Accounts";

    // When false, only people an admin invites can get an account (the admin page's Invite form).
    public bool AllowRegistration { get; set; } = true;

    // Accounts with these emails are made admins once their email is confirmed (at startup, and
    // when they log in). Set at least one in production, e.g. Accounts__AdminEmails__0. Removing an
    // email here doesn't take the role away; do that on the admin page.
    public IList<string> AdminEmails { get; set; } = [];

    // When true, the Admin role only works for accounts protected by two-factor authentication
    // (or that sign in only with passkeys): other admins' tokens leave the role out, so the back
    // office refuses them until they set it up in Settings (Identity/TwoFactor.cs).
    public bool RequireTwoFactorForAdmins { get; set; }

    // When true, every account must be protected by two-factor authentication (or sign in only
    // with passkeys): others can sign in, but only to set it up (Identity/RequiredTwoFactor.cs).
    public bool RequireTwoFactor { get; set; }

    // How many requests a signed-in user may make a minute, over every endpoint, before 429 Too
    // Many Requests; 0 for no limit (Identity/AuthRateLimiting.cs).
    public int RequestsPerMinute { get; set; } = 600;

    // The name an authenticator app shows next to the account (two-factor authentication).
    public string TwoFactorIssuer { get; set; } = "Api Host";

    // When true, new passwords that are known from data breaches are refused, checked with Have I
    // Been Pwned without sending the password (Identity/BreachedPasswords.cs). Off by default, as it
    // calls an outside service.
    public bool RejectBreachedPasswords { get; set; }

    // Words new passwords mustn't be built from, besides the user's email and the app's name: your
    // product, company and brand names, for example (Identity/CommonPasswords.cs).
    public IList<string> PasswordBlockedWords { get; set; } = [];

    // When true, sign-up has an unticked "Send me product news" box, and Settings → Preferences a
    // switch for it; the choice is kept in UserPreferences.ProductNews. Turn it off if the app
    // doesn't send product news.
    public bool AskForProductNews { get; set; } = true;

    public bool IsAdminEmail(string? email)
        => email is not null && AdminEmails.Contains(email, StringComparer.OrdinalIgnoreCase);
}
