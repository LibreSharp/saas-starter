using System.ComponentModel.DataAnnotations;

namespace ApiHost.Identity;

public class RefreshToken
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public DateTimeOffset? RevokedAtUtc { get; set; }
    public string? ReplacedByTokenHash { get; set; }

    // The sign-in this token belongs to, kept when the token is replaced, so Settings can list each
    // signed-in device once and sign one out (Features/Account/SessionEndpoints.cs).
    public Guid SessionId { get; set; }

    public DateTimeOffset SessionStartedAtUtc { get; set; }

    // The browser's User-Agent when the session started, to describe the device.
    [MaxLength(MaxUserAgentLength)]
    public string? UserAgent { get; set; }

    public const int MaxUserAgentLength = 300;

    // The session's ID. Tokens stored before sessions were recorded have none: each is its own.
    public Guid SessionKey() => SessionId == Guid.Empty ? Id : SessionId;

    public DateTimeOffset SessionStart() => SessionStartedAtUtc == default ? CreatedAtUtc : SessionStartedAtUtc;
#if (Saas)

    // The organisation the session works in, kept when its tokens are refreshed.
    public Guid? OrganisationId { get; set; }
#endif

    public bool IsActive => RevokedAtUtc is null && DateTimeOffset.UtcNow < ExpiresAtUtc;
}
