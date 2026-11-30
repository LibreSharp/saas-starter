using System.Collections.Frozen;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace ApiHost.Identity;

// Refuses new passwords that are easy to guess, as NIST SP 800-63B and OWASP ASVS (V6.2.4, V6.2.11)
// ask, while any password of 8 characters or more that isn't one of these is accepted (no rules
// about upper case, digits or symbols, which only make passwords harder to remember):
// - one of the 10,000 most common passwords of 8 characters or more (common-passwords.txt, from
//   SecLists' Pwdb_top-100000 list, MIT licence), in any case;
// - one that is mostly a word from its context: the user's email address, the app's name, or the
//   words in Accounts:PasswordBlockedWords (your product and company names). Taking those words out
//   must leave at least 8 characters, so "ApiHost2024!" is refused but a long passphrase that
//   happens to contain the app's name isn't.
// It runs wherever Identity checks a new password: registering, changing or resetting it, and
// accepting an invitation. Accounts:RejectBreachedPasswords adds a check of a far longer list.
public class CommonPasswordValidator(IOptions<AccountOptions> options) : IPasswordValidator<ApplicationUser>
{
    public const string CommonErrorCode = "CommonPassword";
    public const string ContextErrorCode = "PasswordFromContext";

    // The app's name, as the template's sourceName: generating an app replaces it with the app's.
    public const string AppName = "ApiHost";

    private static readonly Lazy<FrozenSet<string>> Common = new(Load);

    public Task<IdentityResult> ValidateAsync(UserManager<ApplicationUser> manager, ApplicationUser user, string? password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return Task.FromResult(IdentityResult.Success);
        }

        if (IsCommon(password))
        {
            return Task.FromResult(IdentityResult.Failed(new IdentityError
            {
                Code = CommonErrorCode,
                Description = "This is one of the most common passwords, so it's among the first that attackers try. Choose another.",
            }));
        }

        if (IsMostlyContext(password, ContextWords(user.Email, options.Value.PasswordBlockedWords), manager.Options.Password.RequiredLength))
        {
            return Task.FromResult(IdentityResult.Failed(new IdentityError
            {
                Code = ContextErrorCode,
                Description = "This password is too close to your email address or this app's name. Choose another.",
            }));
        }

        return Task.FromResult(IdentityResult.Success);
    }

    public static bool IsCommon(string password) => Common.Value.Contains(password.ToLowerInvariant());

    // The words a password mustn't be built from: the whole email and the part before the @, the
    // parts of the app's name (MyCompany.Crm: "mycompany", "crm"), and the configured words. Words
    // shorter than 3 letters would refuse too much.
    public static IEnumerable<string> ContextWords(string? email, IEnumerable<string> blockedWords)
    {
        IEnumerable<string?> words = [email, email?.Split('@')[0], .. AppName.Split('.', '-', '_'), .. blockedWords];
        return words
            .Where(word => !string.IsNullOrWhiteSpace(word) && word.Trim().Length >= 3)
            .Select(word => word!.Trim().ToLowerInvariant())
            .Distinct(StringComparer.Ordinal)
            // Longest first, so "jane.doe@example.com" goes before "jane.doe".
            .OrderByDescending(word => word.Length);
    }

    public static bool IsMostlyContext(string password, IEnumerable<string> words, int requiredLength)
    {
        var rest = password.ToLowerInvariant();
        foreach (var word in words)
        {
            rest = rest.Replace(word, "", StringComparison.Ordinal);
        }

        return rest.Length < password.Length && rest.Length < Math.Max(requiredLength, 8);
    }

    private static FrozenSet<string> Load()
    {
        using var stream = typeof(CommonPasswordValidator).Assembly.GetManifestResourceStream("common-passwords.txt")
            ?? throw new InvalidOperationException("The embedded resource common-passwords.txt is missing.");
        using var reader = new StreamReader(stream);
        var passwords = new HashSet<string>(StringComparer.Ordinal);
        while (reader.ReadLine() is { } line)
        {
            if (line.Length > 0)
            {
                passwords.Add(line);
            }
        }

        return passwords.ToFrozenSet(StringComparer.Ordinal);
    }
}
