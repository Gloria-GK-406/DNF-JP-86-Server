using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Parties;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Parties;

internal sealed class AuraPartyTeleportDomainService(
    IPartyService parties, IOnlineCharacterRuntimeDomainService online,
    ICharacterBusinessInventoryDomainService inventories, IAuraPartyTeleportContentSource content,
    TimeProvider clock) : IAuraPartyTeleportDomainService
{
    private static readonly TimeSpan ConfirmationWindow = TimeSpan.FromSeconds(10);
    private readonly Dictionary<PartyKey, AuraPartyTeleportInvitation> pending = [];
    private readonly Dictionary<CharacterId, DateTimeOffset> cooldowns = [];

    public async ValueTask<AuraPartyTeleportInvitation?> OpenAsync(SelectedSessionIdentity leader,
        GuildPartyTeleportTarget target, GuildPartyTeleportPlan plan, CancellationToken ct)
    {
        var party = PartyOf(leader);
        if (party.IsVirtual || party.IsLeased || party.LeaderWireUserId != leader.WireUserId
            || pending.ContainsKey(party.Key) || cooldowns.GetValueOrDefault(leader.CharacterId) > clock.GetUtcNow()
            || await ReadAuraAsync(leader, ct).ConfigureAwait(false) is not { } aura
            || content.CooldownOf(aura.ItemId) is not { } cooldown)
            return null;

        var byCharacter = plan.Members.ToDictionary(member => member.Session.CharacterId);
        var members = party.Members.Select(member =>
            new AuraPartyTeleportMember(byCharacter[member.CharacterId].Session, member.Slot,
                member.WireUserId == leader.WireUserId)).ToArray();
        var invitation = new AuraPartyTeleportInvitation(party.Key, party.Revision, leader, party.LeaderMember.Slot,
            byCharacter[leader.CharacterId].Area, target, aura.Uid, cooldown, clock.GetUtcNow() + ConfirmationWindow, members);
        pending.Add(party.Key, invitation);
        return invitation;
    }

    public AuraPartyTeleportDecision? Respond(SelectedSessionIdentity actor, bool accept)
    {
        var party = PartyOf(actor);
        if (!pending.TryGetValue(party.Key, out var invitation)
            || invitation.Members.SingleOrDefault(member => member.Session == actor) is not { } answering)
            return null;

        if (IsInvalid(invitation))
            return End(invitation, AuraPartyTeleportOutcome.Cancelled);
        if (actor == invitation.Leader)
            return accept ? null : End(invitation, AuraPartyTeleportOutcome.Cancelled);
        if (answering.Accepted)
            return null;
        if (!accept)
            return End(invitation, AuraPartyTeleportOutcome.Declined);

        var members = invitation.Members.Select(member =>
            member == answering ? member with { Accepted = true } : member).ToArray();
        invitation = invitation with { Members = members };
        if (members.All(member => member.Accepted))
            return End(invitation, AuraPartyTeleportOutcome.Ready);
        pending[party.Key] = invitation;
        return new(invitation, AuraPartyTeleportOutcome.Waiting);
    }

    public async ValueTask<bool> CanCompleteAsync(AuraPartyTeleportInvitation invitation, CancellationToken ct) =>
        !IsInvalid(invitation)
        && await ReadAuraAsync(invitation.Leader, ct).ConfigureAwait(false) is { } aura && aura.Uid == invitation.Aura
        && content.CooldownOf(aura.ItemId) == invitation.Cooldown;

    public void StartCooldown(AuraPartyTeleportInvitation invitation) =>
        cooldowns[invitation.Leader.CharacterId] = clock.GetUtcNow() + invitation.Cooldown;

    public IReadOnlyList<AuraPartyTeleportInvitation> RemoveInvalid()
    {
        var invalid = pending.Values.Where(IsInvalid).ToArray();
        foreach (var invitation in invalid)
            pending.Remove(invitation.Party);
        var now = clock.GetUtcNow();
        foreach (var character in cooldowns.Where(pair => pair.Value <= now).Select(pair => pair.Key).ToArray())
            cooldowns.Remove(character);
        return invalid;
    }

    private bool IsInvalid(AuraPartyTeleportInvitation invitation)
    {
        if (clock.GetUtcNow() >= invitation.Deadline)
            return true;
        var party = PartyOf(invitation.Leader);
        return party.Key != invitation.Party || party.Revision != invitation.Revision || party.IsLeased
            || invitation.Members.Any(member => online.StandingOf(member.Session) is not { SharesTownPresence: true } standing
                || standing.Area != invitation.Origin);
    }

    private AuraPartyTeleportDecision End(AuraPartyTeleportInvitation invitation, AuraPartyTeleportOutcome outcome)
    {
        pending.Remove(invitation.Party);
        return new(invitation, outcome);
    }

    private PartySnapshot PartyOf(SelectedSessionIdentity session) =>
        parties.FindParty(new(session.AccountId, session.CharacterId, session.WireUserId, null));

    private async ValueTask<(ItemIdentity Uid, int ItemId)?> ReadAuraAsync(SelectedSessionIdentity leader, CancellationToken ct)
    {
        var worn = inventories.GetStore(leader.CharacterId, BusinessInventoryStoreKind.Avatar)
            .FindContainer(BusinessInventorySpace.WornAvatar);
        var held = worn is null ? null : await worn.GetAsync(9, ct).ConfigureAwait(false);
        if (held is not { ItemUid: { } uid, Snapshot: { AvatarDetail.DeleteDate: 0 } snapshot }
            || snapshot.Lifetime.IsExpired(clock.GetUtcNow()))
            return null;
        return (uid, held.ItemId);
    }
}
