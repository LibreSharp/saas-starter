using System.Security.Cryptography;
using System.Text;
using ApiHost.Integrations.Mcp;

namespace ApiHost.Integrations.OAuth;

// An application that signs people in through this app's authorization server, such as an AI
// assistant adding it as a connector. Registered by the client itself (POST /connect/register).
// A public client: it has no secret, and proves itself with PKCE. Not tenanted.
public class OAuthClient
{
    // What the client sends as client_id.
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    // Exact addresses the person may be sent back to (an http address on the loopback interface
    // matches on any port).
    public string[] RedirectUris { get; set; } = [];

    public DateTimeOffset CreatedAt { get; set; }
}

// What a person approved: this client may act as them, in this organisation, with these scopes,
// until it's revoked. It's what Settings lists. Every token belongs to one.
public class OAuthGrant
{
    public Guid Id { get; set; }

    public Guid ClientId { get; set; }

    // The client's name when it was approved, so the list still reads if the client goes.
    public string ClientName { get; set; } = string.Empty;

    public string UserId { get; set; } = string.Empty;

    public Guid OrganisationId { get; set; }

    // Space-separated OAuthScopes.
    public string Scope { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    // When the client first traded the code for tokens; a grant that never was isn't listed.
    public DateTimeOffset? ActivatedAt { get; set; }

    public DateTimeOffset? LastUsedAt { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }

    public IReadOnlyList<string> Scopes => Scope.Split(' ', StringSplitOptions.RemoveEmptyEntries);
}

public static class OAuthTokenKinds
{
    public const string Code = "code";
    public const string Access = "access";
    public const string Refresh = "refresh";
}

// An authorization code, access token or refresh token. Only the SHA-256 hash is stored.
public class OAuthToken
{
    public Guid Id { get; set; }

    public Guid GrantId { get; set; }

    // One of OAuthTokenKinds.
    public string Kind { get; set; } = string.Empty;

    public string Hash { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    // A code or refresh token that has been traded in. Using one again means it was stolen.
    public DateTimeOffset? UsedAt { get; set; }

    // Of a code only: what the authorization request asked, checked when it's traded in.
    public string? CodeChallenge { get; set; }

    public string? RedirectUri { get; set; }
}

public static class OAuthScopes
{
    // What a token may do at /mcp.
    public const string Read = McpResource.ReadScope;
    public const string Write = McpResource.WriteScope;

    public static readonly IReadOnlyList<string> All = [Read, Write];

    // Write includes read. What's left after dropping scopes this server doesn't have, or null if
    // there are none.
    public static string? Normalise(string? requested)
    {
        var scopes = (requested ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (scopes.Length == 0)
        {
            return Read;
        }

        if (scopes.Any(scope => !All.Contains(scope, StringComparer.Ordinal)))
        {
            return null;
        }

        return string.Join(' ', All.Where(scope => scopes.Contains(scope, StringComparer.Ordinal)));
    }
}

public class OAuthOptions
{
    public const string SectionName = "OAuth";

    // Not long: a client that's still connected refreshes.
    public int AccessTokenLifetimeMinutes { get; set; } = 60;

    // Unused for this long, a connection stops working until the person approves it again.
    public int RefreshTokenLifetimeDays { get; set; } = 30;

    // How long a client has to trade the code for tokens.
    public int CodeLifetimeSeconds { get; set; } = 60;

    // Clients that registered themselves and nobody has connected: at most this many, so a script
    // can't fill the table. Connected clients don't count, so they can't keep others out.
    public int MaxUnconnectedClients { get; set; } = 5000;

    // Connections one person may have at once, so one account can't make clients without end.
    public int MaxConnectionsPerPerson { get; set; } = 50;

    public int MaxRedirectUrisPerClient { get; set; } = 10;

    // A client nobody has connected, and an approval a client never completed, are deleted after
    // this long (OAuthPruning).
    public int UnconnectedLifetimeHours { get; set; } = 24;

    // When the cap is reached, clients nobody connected within this long are deleted before refusing
    // a new one, so a script that fills the cap blocks registration for minutes, not a day.
    public int UnconnectedLifetimeAtCapMinutes { get; set; } = 10;

    // How often OAuthPruning runs.
    public int PruneIntervalMinutes { get; set; } = 60;
}

public static class OAuthSecrets
{
    public const string AccessPrefix = "oat_";
    public const string RefreshPrefix = "ort_";
    public const string CodePrefix = "oac_";

    // 256 random bits, as URL-safe text, with a prefix that tells the kind apart.
    public static string Create(string prefix)
        => prefix + Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static string Hash(string secret) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));

    // RFC 7636, S256: BASE64URL(SHA256(verifier)) equals the challenge sent when authorizing.
    public static bool PkceMatches(string verifier, string challenge)
    {
        if (verifier.Length is < 43 or > 128)
        {
            return false;
        }

        var computed = Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(computed), Encoding.ASCII.GetBytes(challenge));
    }
}
