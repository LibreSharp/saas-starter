using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;

namespace ApiHost.Identity;

// Two-factor authentication with an authenticator app (TOTP: Google Authenticator, 1Password,
// Microsoft Authenticator, ...), through ASP.NET Core Identity:
// - Settings turns it on: the app scans a key (shown as a QR code), and one code from it proves
//   the setup worked. The user then gets recovery codes, each usable once, for when they lose
//   their phone (Features/Account/TwoFactorEndpoints.cs).
// - Signing in with a password, or with Google or GitHub, then needs a code as well: the first
//   step returns a ticket instead of tokens, and POST /api/auth/two-factor swaps the ticket and a
//   code for tokens (Features/Auth/TwoFactorLoginEndpoint.cs).
// - Passkeys don't ask for a code: a passkey is already two factors (the device, and the
//   fingerprint, face or PIN that unlocks it).
// - Wrong codes count towards the same lockout as wrong passwords.
public static class TwoFactor
{
    public const int RecoveryCodeCount = 10;

    public const string WrongCodeMessage = "That code didn't work. Check the time on your phone is right, and try the newest code.";

    // Before a change that someone with only a stolen session (a browser left signed in, or a
    // copied token) mustn't be able to make: a new email address, or deleting the account. It
    // asks for the password, if the account has one, and a code if two-factor authentication is
    // on. Wrong ones count towards the same lockout as at login, so they can't be guessed. Null
    // when they match; otherwise the problem, under passwordField or TwoFactorCodeField.
    public static async Task<Microsoft.AspNetCore.Http.HttpResults.ValidationProblem?> ConfirmItsYouAsync(
        this UserManager<ApplicationUser> userManager, ApplicationUser user, string? password, string? twoFactorCode, string passwordField)
    {
        if (await userManager.IsLockedOutAsync(user))
        {
            return IdentityResultExtensions.ValidationProblem(passwordField, "Too many failed attempts. Try again later.");
        }

        if (await userManager.HasPasswordAsync(user))
        {
            if (string.IsNullOrEmpty(password))
            {
                return IdentityResultExtensions.ValidationProblem(passwordField, "Enter your password to confirm.");
            }

            if (!await userManager.CheckPasswordAsync(user, password))
            {
                await userManager.AccessFailedAsync(user);
                return IdentityResultExtensions.ValidationProblem(passwordField, "The password is incorrect.");
            }
        }

        if (await userManager.GetTwoFactorEnabledAsync(user))
        {
            if (string.IsNullOrWhiteSpace(twoFactorCode))
            {
                return IdentityResultExtensions.ValidationProblem(TwoFactorCodeField, "Enter the code from your authenticator app.");
            }

            if (!await userManager.VerifyTwoFactorCodeAsync(user, twoFactorCode))
            {
                await userManager.AccessFailedAsync(user);
                return IdentityResultExtensions.ValidationProblem(TwoFactorCodeField, WrongCodeMessage);
            }
        }

        await userManager.ResetAccessFailedCountAsync(user);
        return null;
    }

    public const string TwoFactorCodeField = "TwoFactorCode";

    // A code from the authenticator app, or one of the recovery codes (which is then used up).
    // Spaces are ignored, and recovery codes may be typed in lower case.
    public static async Task<bool> VerifyTwoFactorCodeAsync(this UserManager<ApplicationUser> userManager, ApplicationUser user, string code)
    {
        var compact = code.Replace(" ", string.Empty, StringComparison.Ordinal).Trim();
        if (compact.Length == 6 && compact.All(char.IsAsciiDigit))
        {
            return await userManager.VerifyTwoFactorTokenAsync(user, userManager.Options.Tokens.AuthenticatorTokenProvider, compact);
        }

        return compact.Length > 0
               && (await userManager.RedeemTwoFactorRecoveryCodeAsync(user, compact.ToUpperInvariant())).Succeeded;
    }

    // Every way this account can sign in asks for a second factor: two-factor authentication is
    // on, or it signs in only with passkeys (no password, no Google or GitHub).
    public static async Task<bool> IsTwoFactorProtectedAsync(this UserManager<ApplicationUser> userManager, ApplicationUser user)
        => await userManager.GetTwoFactorEnabledAsync(user)
           || (!await userManager.HasPasswordAsync(user)
               && (await userManager.GetLoginsAsync(user)).Count == 0
               && (await userManager.GetPasskeysAsync(user)).Count > 0);

    // An account that must set up two-factor authentication before doing anything else
    // (Accounts:RequireTwoFactor).
    public static async Task<bool> NeedsTwoFactorSetupAsync(this UserManager<ApplicationUser> userManager, ApplicationUser user, AccountOptions options)
        => options.RequireTwoFactor && !await userManager.IsTwoFactorProtectedAsync(user);

    // An admin who must set up two-factor authentication before using the back office
    // (Accounts:RequireTwoFactorForAdmins).
    public static async Task<bool> AdminNeedsTwoFactorAsync(
        this UserManager<ApplicationUser> userManager, ApplicationUser user, IEnumerable<string> roles, AccountOptions options)
        => options.RequireTwoFactorForAdmins
           && roles.Contains(AppRoles.Admin, StringComparer.Ordinal)
           && !await userManager.IsTwoFactorProtectedAsync(user);

    // Turns it off and forgets the key and recovery codes, so turning it on again means scanning
    // a new key.
    public static async Task<IdentityResult> TurnOffTwoFactorAsync(this UserManager<ApplicationUser> userManager, ApplicationUser user)
    {
        var result = await userManager.SetTwoFactorEnabledAsync(user, false);
        if (!result.Succeeded)
        {
            return result;
        }

        await userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 0);
        return await userManager.ResetAuthenticatorKeyAsync(user);
    }

    // The key as people type it into an app that can't scan: groups of four, lower case.
    public static string FormatKey(string unformattedKey)
    {
        var result = new StringBuilder();
        for (var i = 0; i < unformattedKey.Length; i += 4)
        {
            if (i > 0)
            {
                result.Append(' ');
            }

            result.Append(unformattedKey.AsSpan(i, Math.Min(4, unformattedKey.Length - i)));
        }

        return result.ToString().ToLowerInvariant();
    }

    // The otpauth:// address an authenticator app reads from the QR code.
    public static string AuthenticatorUri(string issuer, string email, string unformattedKey)
        => string.Create(CultureInfo.InvariantCulture,
            $"otpauth://totp/{Uri.EscapeDataString(issuer)}:{Uri.EscapeDataString(email)}?secret={unformattedKey}&issuer={Uri.EscapeDataString(issuer)}&digits=6");
}

// After the password (or Google/GitHub) step of a sign-in: who is signing in, encrypted and valid
// for five minutes, for the code step. It also holds the user's security stamp, so changing the
// password or turning two-factor off makes it useless.
public class TwoFactorTickets(IDataProtectionProvider dataProtection)
{
    private readonly ITimeLimitedDataProtector _protector =
        dataProtection.CreateProtector("TwoFactorLogin").ToTimeLimitedDataProtector();

    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    public string Create(ApplicationUser user) => _protector.Protect($"{user.Id}\n{user.SecurityStamp}", Lifetime);

    public async Task<ApplicationUser?> ReadAsync(string ticket, UserManager<ApplicationUser> userManager)
    {
        string value;
        try
        {
            value = _protector.Unprotect(ticket);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null; // Tampered with, or expired.
        }

        var parts = value.Split('\n');
        if (parts.Length != 2 || await userManager.FindByIdAsync(parts[0]) is not { } user)
        {
            return null;
        }

        return string.Equals(user.SecurityStamp, parts[1], StringComparison.Ordinal) ? user : null;
    }
}
