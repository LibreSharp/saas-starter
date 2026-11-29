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

    // The name an authenticator app shows next to the account (two-factor authentication).
    public string TwoFactorIssuer { get; set; } = "ApiHost";

    public bool IsAdminEmail(string? email)
        => email is not null && AdminEmails.Contains(email, StringComparer.OrdinalIgnoreCase);
}
