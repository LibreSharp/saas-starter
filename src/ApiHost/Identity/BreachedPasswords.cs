using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;

namespace ApiHost.Identity;

// Refuses passwords that are known from data breaches (Accounts:RejectBreachedPasswords), as NIST
// SP 800-63B advises: attackers try those first. It uses Have I Been Pwned's Pwned Passwords
// (https://haveibeenpwned.com/API/v3#PwnedPasswords; free, no key):
// - Only the first five characters of the password's SHA-1 hash are sent. The service answers
//   with every breached hash starting with them (several hundred, padded with made-up ones so the
//   answer's size gives nothing away), and the match is made here. The password, and its whole
//   hash, never leave the server.
// - If the service doesn't answer within a few seconds, the password is accepted and a warning
//   logged: an outage there shouldn't stop people signing up.
// It runs wherever Identity checks a new password: registering, changing or resetting it, and
// accepting an invitation.
public class BreachedPasswordValidator(HttpClient http, ILogger<BreachedPasswordValidator> logger) : IPasswordValidator<ApplicationUser>
{
    public const string ErrorCode = "BreachedPassword";

    public static readonly Uri BaseAddress = new("https://api.pwnedpasswords.com/");

    public async Task<IdentityResult> ValidateAsync(UserManager<ApplicationUser> manager, ApplicationUser user, string? password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return IdentityResult.Success;
        }

#pragma warning disable CA5350 // SHA-1 is what the service indexes by; it isn't used for security here.
        var hash = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(password)));
#pragma warning restore CA5350
        string range;
        try
        {
            range = await http.GetStringAsync(new Uri($"range/{hash[..5]}", UriKind.Relative));
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(exception, "Couldn't check the password against Pwned Passwords, so it was accepted");
            return IdentityResult.Success;
        }

        return IsListed(range, hash[5..])
            ? IdentityResult.Failed(new IdentityError
            {
                Code = ErrorCode,
                Description = "This password has appeared in a data breach, so it's one of the first that attackers try. Choose another.",
            })
            : IdentityResult.Success;
    }

    // The answer has a line "SUFFIX:COUNT" for each hash; the padding has a count of 0.
    public static bool IsListed(string range, string hashSuffix)
    {
        foreach (var line in range.AsSpan().EnumerateLines())
        {
            var colon = line.IndexOf(':');
            if (colon > 0
                && line[..colon].Equals(hashSuffix, StringComparison.OrdinalIgnoreCase)
                && int.TryParse(line[(colon + 1)..].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var count)
                && count > 0)
            {
                return true;
            }
        }

        return false;
    }
}

public static class BreachedPasswords
{
    // Only when Accounts:RejectBreachedPasswords is true.
    public static void AddBreachedPasswordCheck(this IServiceCollection services, IConfiguration configuration)
    {
        if (!configuration.GetValue<bool>($"{AccountOptions.SectionName}:{nameof(AccountOptions.RejectBreachedPasswords)}"))
        {
            return;
        }

        services.AddHttpClient<BreachedPasswordValidator>(client =>
        {
            client.BaseAddress = BreachedPasswordValidator.BaseAddress;
            client.Timeout = TimeSpan.FromSeconds(3);
            // Padding: every answer is about the same size (see above).
            client.DefaultRequestHeaders.Add("Add-Padding", "true");
            client.DefaultRequestHeaders.UserAgent.ParseAdd("ApiHost-password-check");
        });
        services.AddScoped<IPasswordValidator<ApplicationUser>>(provider => provider.GetRequiredService<BreachedPasswordValidator>());
    }
}
