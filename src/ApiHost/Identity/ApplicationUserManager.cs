using System.Globalization;
using ApiHost.Identity.Email;
using Microsoft.AspNetCore.Identity;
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
public class ApplicationUserManager : UserManager<ApplicationUser>
{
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

    public override async Task<IdentityResult> RedeemTwoFactorRecoveryCodeAsync(ApplicationUser user, string code)
    {
        var result = await base.RedeemTwoFactorRecoveryCodeAsync(user, code);
        if (result.Succeeded)
        {
            var left = await CountRecoveryCodesAsync(user);
            await NotifyAsync(user, SecurityChange.RecoveryCodeUsed, left.ToString(CultureInfo.InvariantCulture));
        }

        return result;
    }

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
