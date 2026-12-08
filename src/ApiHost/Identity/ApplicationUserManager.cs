using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ApiHost.Identity.Email;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Wolverine;

namespace ApiHost.Identity;

// Identity's UserManager, emailing two things wherever they happen (signing in, confirming it's
// you before a change, turning two-factor off), so no endpoint can forget to:
// - "Your account was locked": too many wrong passwords or codes in a row, which may be someone
//   guessing. Once per lockout, so at most one email every Lockout.DefaultLockoutTimeSpan.
// - "A recovery code was used": someone who has one may also have the password, so the owner needs
//   to know at once, with how many are left.
// Registered in IdentityJwtSetup (AddUserManager). The emails are published straight away, not
// with an endpoint's other messages: the failed count or the used-up code is already saved by
// then, even when the request is refused.
//
// It also makes second factors single-use (OWASP ASVS V6.5):
// - A code from an authenticator app works once: Identity accepts it for about a minute and a
//   half, so a code someone saw over a shoulder would otherwise still work. Used codes are
//   remembered in memory, per instance.
// - Recovery codes are stored only as SHA-256 hashes. Each has 125 random bits, so (like an API
//   key) a fast hash is enough: nobody can guess one from its hash. Codes stored in full before
//   v0.10.0 work until they're used or replaced.
public class ApplicationUserManager : UserManager<ApplicationUser>
{
    // 32 letters and digits that can't be mistaken for each other (no I, O, 0 or 1).
    private const string RecoveryCodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    // Identity's own recovery codes (XXXXX-XXXXX), which apps before v0.10.0 stored in full.
    private const int LegacyRecoveryCodeLength = 11;

    private static readonly TimeSpan UsedCodeMemory = TimeSpan.FromMinutes(5);

    private readonly IServiceProvider _services;

    public ApplicationUserManager(
        IUserStore<ApplicationUser> store,
        IOptions<IdentityOptions> optionsAccessor,
        IPasswordHasher<ApplicationUser> passwordHasher,
        IEnumerable<IUserValidator<ApplicationUser>> userValidators,
        IEnumerable<IPasswordValidator<ApplicationUser>> passwordValidators,
        ILookupNormalizer keyNormalizer,
        IdentityErrorDescriber errors,
        IServiceProvider services,
        ILogger<UserManager<ApplicationUser>> logger)
        : base(store, optionsAccessor, passwordHasher, userValidators, passwordValidators, keyNormalizer, errors, services, logger)
    {
        _services = services;
    }

    public override async Task<IdentityResult> AccessFailedAsync(ApplicationUser user)
    {
        var wasLockedOut = await IsLockedOutAsync(user);
        var result = await base.AccessFailedAsync(user);
        if (result.Succeeded && !wasLockedOut && await IsLockedOutAsync(user))
        {
            var minutes = Math.Max(1, (int)Math.Ceiling(Options.Lockout.DefaultLockoutTimeSpan.TotalMinutes));
            await NotifyAsync(user, SecurityChange.AccountLocked, minutes.ToString(CultureInfo.InvariantCulture));
        }

        return result;
    }

    public override async Task<bool> VerifyTwoFactorTokenAsync(ApplicationUser user, string tokenProvider, string token)
    {
        if (!string.Equals(tokenProvider, Options.Tokens.AuthenticatorTokenProvider, StringComparison.Ordinal))
        {
            return await base.VerifyTwoFactorTokenAsync(user, tokenProvider, token);
        }

        var cache = _services.GetRequiredService<IMemoryCache>();
        var key = $"used-authenticator-code:{user.Id}:{token}";
        if (cache.TryGetValue(key, out _))
        {
            return false;
        }

        var valid = await base.VerifyTwoFactorTokenAsync(user, tokenProvider, token);
        if (valid)
        {
            cache.Set(key, true, UsedCodeMemory);
        }

        return valid;
    }

    // Five groups of five (ABCDE-FGHJK-...), stored as hashes; the user sees them once.
    public override async Task<IEnumerable<string>?> GenerateNewTwoFactorRecoveryCodesAsync(ApplicationUser user, int number)
    {
        ThrowIfDisposed();
        if (Store is not IUserTwoFactorRecoveryCodeStore<ApplicationUser> store)
        {
            throw new NotSupportedException("The user store doesn't keep recovery codes.");
        }

        var codes = Enumerable.Range(0, number).Select(_ => NewRecoveryCode()).ToList();
        await store.ReplaceCodesAsync(user, codes.Select(HashRecoveryCode), CancellationToken);
        return (await UpdateAsync(user)).Succeeded ? codes : null;
    }

    public static string HashRecoveryCode(string code)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code.Trim().ToUpperInvariant())));

    private static string NewRecoveryCode()
    {
        var letters = RandomNumberGenerator.GetItems<char>(RecoveryCodeAlphabet, 25);
        return string.Join('-', letters.Chunk(5).Select(group => new string(group)));
    }

    public override async Task<IdentityResult> RedeemTwoFactorRecoveryCodeAsync(ApplicationUser user, string code)
    {
        var result = await base.RedeemTwoFactorRecoveryCodeAsync(user, HashRecoveryCode(code));
        if (!result.Succeeded && code.Trim().Length <= LegacyRecoveryCodeLength)
        {
            // Stored in full, before v0.10.0. Only codes that short: a stored hash mustn't work
            // as a code.
            result = await base.RedeemTwoFactorRecoveryCodeAsync(user, code);
        }

        if (result.Succeeded)
        {
            var left = await CountRecoveryCodesAsync(user);
            await NotifyAsync(user, SecurityChange.RecoveryCodeUsed, left.ToString(CultureInfo.InvariantCulture));
        }

        return result;
    }

    // Identity's methods return an IdentityResult, so there's no way to hand messages back to the
    // endpoint: the bus is resolved from the request's scope, which is the endpoint's own (the
    // endpoint's code uses service location for UserManager; see IdentityJwtSetup), so the notice
    // goes out with its transaction.
    private async Task NotifyAsync(ApplicationUser user, SecurityChange change, string detail)
    {
        var configuration = _services.GetRequiredService<IConfiguration>();
        var httpContext = _services.GetRequiredService<IHttpContextAccessor>().HttpContext;
        var clientUrl = httpContext is null
            ? configuration[ClientUrl.Setting]?.TrimEnd('/') ?? string.Empty
            : ClientUrl.For(configuration, httpContext);
        await _services.GetRequiredService<IMessageBus>().PublishAsync(new SendSecurityNotice(user.Id, change, clientUrl, detail));
    }
}
