using System.ComponentModel.DataAnnotations;

namespace ApiHost.Organisations;

// A team that owns data. Every Todo belongs to an organisation: Wolverine's multi-tenancy, with
// the organisation's id as the tenant id. A user can belong to several, and works in one at a
// time: the one in their access token (OrganisationClaims).
public class Organisation
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    // The uploaded logo's key in file storage (Pictures/PictureFiles.cs), if any.
    [MaxLength(200)]
    public string? LogoKey { get; set; }

    // Suspended by an admin (the back office): nobody can work in it until it's unsuspended.
    public DateTimeOffset? SuspendedAt { get; set; }

    public string? SuspensionReason { get; set; }

    // The back office's notes about the organisation, for admins only.
    public string? AdminNotes { get; set; }

    // Set by an owner: only members with two-factor authentication on (or who sign in only with
    // passkeys) can work in it (Identity/TwoFactor.cs).
    public bool RequireTwoFactor { get; set; }

    // Set by an owner: AI assistants can't reach the organisation's data. /mcp refuses every
    // request, by API key or connected app, and nobody can connect a new one. API keys keep working
    // elsewhere. Stored this way round so that existing organisations allow them.
    public bool BlockAiAssistants { get; set; }
}

// A user's place in an organisation.
public class Membership
{
    public Guid Id { get; set; }

    public Guid OrganisationId { get; set; }

    public string UserId { get; set; } = string.Empty;

    public string Role { get; set; } = OrganisationRoles.Member;

    public DateTimeOffset JoinedAt { get; set; }

    // When the user last started working in this organisation: a new session starts there.
    public DateTimeOffset LastUsedAt { get; set; }
}

// Owner: everything, including renaming or deleting the organisation and choosing its owners.
// Admin: invites and removes members, and changes their roles, except owners'.
// Member: uses the app.
// There is always at least one owner.
public static class OrganisationRoles
{
    public const string Owner = "Owner";
    public const string Admin = "Admin";
    public const string Member = "Member";

    public static readonly IReadOnlyList<string> All = [Owner, Admin, Member];

    public static bool CanManageMembers(string role) => role is Owner or Admin;
}

// An organisation as one of the signed-in user's: IsCurrent for the one their token is for.
// LogoUrl and PictureUrl: the uploaded logo or picture (Pictures/PictureFiles.cs), or null.
// RequiresTwoFactor: the organisation only lets in members with two-factor authentication on.
public record UserOrganisation(Guid Id, string Name, string Role, bool IsCurrent, string? LogoUrl, bool RequiresTwoFactor);

// TwoFactorEnabled: they have two-factor authentication on, so an organisation that requires it
// lets them in (as it does people who sign in only with passkeys).
public record OrganisationMember(string UserId, string Email, string? DisplayName, string Role, DateTimeOffset JoinedAt, string? PictureUrl, bool TwoFactorEnabled);

public static class OrganisationNames
{
    public const int MaxLength = 100;
}
