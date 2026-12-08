using ApiHost.Identity;
using ApiHost.Notifications;
using Wolverine;

namespace ApiHost.Organisations;

public class OrganisationAccess(IOrganisationStore store, TimeProvider clock)
{
    // The organisation a new or refreshed session works in: the preferred one (the session's
    // current one, or the one being switched to) while the user is a member of it, otherwise the
    // one they used last. A user with none (a new account, or one removed from all of theirs)
    // gets their own. hasTwoFactor: the user's account is protected by two-factor authentication.
    public async Task<Guid> ChooseAsync(ApplicationUser user, Guid? preferred, bool hasTwoFactor, CancellationToken cancellationToken)
    {
        // Not one the user can't work in: suspended, or requiring two-factor they haven't got.
        var memberships = new List<Membership>();
        foreach (var membership in await store.MembershipsOfUserAsync(user.Id, cancellationToken))
        {
            if (await store.FindAsync(membership.OrganisationId, cancellationToken) is { SuspendedAt: null } organisation
                && (hasTwoFactor || !organisation.RequireTwoFactor))
            {
                memberships.Add(membership);
            }
        }

        var chosen = memberships.FirstOrDefault(m => m.OrganisationId == preferred)
            ?? memberships.MaxBy(m => m.LastUsedAt);
        if (chosen is not null)
        {
            return chosen.OrganisationId;
        }

        var personal = await CreateAsync(PersonalName(user), user.Id, cancellationToken);
        return personal.Id;
    }

    // A new account's own organisation, named after the user ("Ada's organisation", or the part of
    // their email before the @, capitalised); they can rename it. Shortened to fit an organisation's
    // name.
    public static string PersonalName(ApplicationUser user)
    {
        const string suffix = "'s organisation";
        var owner = (string.IsNullOrWhiteSpace(user.DisplayName) ? Capitalise(user.Email?.Split('@')[0]) : user.DisplayName)?.Trim();
        if (string.IsNullOrEmpty(owner))
        {
            return "My organisation";
        }

        var room = OrganisationNames.MaxLength - suffix.Length;
        return (owner.Length > room ? owner[..room].TrimEnd() : owner) + suffix;
    }

    private static string? Capitalise(string? word) =>
        string.IsNullOrEmpty(word) ? word : char.ToUpperInvariant(word[0]) + word[1..];

    // A new organisation, owned by the user who creates it.
    public async Task<Organisation> CreateAsync(string name, string ownerUserId, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var organisation = new Organisation { Id = Guid.CreateVersion7(), Name = name.Trim(), CreatedAt = now };
        var owner = new Membership
        {
            Id = Guid.CreateVersion7(),
            OrganisationId = organisation.Id,
            UserId = ownerUserId,
            Role = OrganisationRoles.Owner,
            JoinedAt = now,
            LastUsedAt = now,
        };
        await store.CreateAsync(organisation, owner, cancellationToken);
        return organisation;
    }

    // The organisations that would be left without an owner if the user went: those where they
    // are the only owner and someone else is a member. (Ones where they're alone are deleted.)
    public async Task<IReadOnlyList<string>> NeedingAnotherOwnerAsync(string userId, CancellationToken cancellationToken)
    {
        var names = new List<string>();
        foreach (var membership in (await store.MembershipsOfUserAsync(userId, cancellationToken)).Where(m => m.Role == OrganisationRoles.Owner))
        {
            var memberships = await store.MembershipsOfOrganisationAsync(membership.OrganisationId, cancellationToken);
            if (memberships.Count(m => m.Role == OrganisationRoles.Owner) == 1 && memberships.Count > 1)
            {
                names.Add((await store.FindAsync(membership.OrganisationId, cancellationToken))?.Name ?? string.Empty);
            }
        }

        return names;
    }

    // Accepting an invitation: the user joins with the invited role (or keeps their place if
    // they're already a member), the organisation becomes the one they use next, and the
    // invitation is used up. Its owners and admins are notified, by messages sent with the
    // caller's bus (the endpoint's, so they go out with its transaction: Wolverine passes it in).
    public async Task JoinAsync(OrganisationInvitation invitation, string userId, IMessageBus bus, CancellationToken cancellationToken)
    {
        if (await store.FindMembershipAsync(invitation.OrganisationId, userId, cancellationToken) is null)
        {
            var now = clock.GetUtcNow();
            await store.AddMembershipAsync(new Membership
            {
                Id = Guid.CreateVersion7(),
                OrganisationId = invitation.OrganisationId,
                UserId = userId,
                Role = invitation.Role,
                JoinedAt = now,
                LastUsedAt = now,
            }, cancellationToken);
            await NotifyManagersAsync(invitation, userId, bus, cancellationToken);
        }

        await store.RemoveInvitationAsync(invitation, cancellationToken);
    }

    private async Task NotifyManagersAsync(OrganisationInvitation invitation, string userId, IMessageBus bus, CancellationToken cancellationToken)
    {
        var name = (await store.FindAsync(invitation.OrganisationId, cancellationToken))?.Name ?? "your organisation";
        var managers = (await store.MembershipsOfOrganisationAsync(invitation.OrganisationId, cancellationToken))
            .Where(m => m.UserId != userId && OrganisationRoles.CanManageMembers(m.Role));
        foreach (var manager in managers)
        {
            await bus.PublishAsync(new SendNotification(
                manager.UserId,
                NotificationCategories.Members,
                "{0} joined {1}",
                "They joined as {2}.",
                "/organisation/members",
                Arguments: [invitation.Email, name, invitation.Role]));
        }
    }

    // Switching to an organisation makes it the one a new session starts in.
    public async Task MarkUsedAsync(Membership membership, CancellationToken cancellationToken)
    {
        membership.LastUsedAt = clock.GetUtcNow();
        await store.SaveMembershipAsync(membership, cancellationToken);
    }
}
