using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Parties;

namespace Dfo.Server.Application.Parties;

internal sealed class AuraPartyTeleportDomainService(
    IPartyService parties, ITownAreaDomainService towns,
    ICharacterBusinessInventoryDomainService inventories, AuraPartyTeleportRuleService rules,
    TimeProvider clock) : IAuraPartyTeleportDomainService
{
    private readonly Dictionary<PartyKey, AuraPartyTeleportInvitation> pending = [];
    private readonly Dictionary<CharacterId, DateTimeOffset> cooldowns = [];

    public async ValueTask<AuraPartyTeleportInvitation?> OpenAsync(PartyCharacterSnapshot leader,
        GuildPartyTeleportTarget target, GuildPartyTeleportPlan plan, CancellationToken ct)
    {
        var party = parties.FindParty(leader);
        if (party.IsVirtual || party.IsLeased || party.LeaderWireUserId != leader.WireUserId
            || pending.ContainsKey(party.Key) || cooldowns.GetValueOrDefault(leader.CharacterId) > clock.GetUtcNow()
            || rules.Evaluate(await ReadWornAuraAsync(leader.CharacterId, ct).ConfigureAwait(false), clock.GetUtcNow()) is not { } aura)
            return null;

        var byCharacter = plan.Members.ToDictionary(member => member.CharacterId);
        var members = party.Members.Select(member =>
            new AuraPartyTeleportMember(member.Character, member.Slot, byCharacter[member.CharacterId].VisitId,
                member.WireUserId == leader.WireUserId)).ToArray();
        var invitation = new AuraPartyTeleportInvitation(party.Key, party.Revision, leader, party.LeaderMember.Slot,
            byCharacter[leader.CharacterId].Area, target, aura.Uid, aura.Cooldown,
            rules.ConfirmationDeadline(clock.GetUtcNow()), members);
        pending.Add(party.Key, invitation);
        return invitation;
    }

    public AuraPartyTeleportDecision? Respond(PartyCharacterSnapshot actor, bool accept)
    {
        var party = parties.FindParty(actor);
        if (!pending.TryGetValue(party.Key, out var invitation)
            || invitation.Members.SingleOrDefault(member => member.Character.CharacterId == actor.CharacterId)
                is not { } answering)
            return null;

        if (IsInvalid(invitation))
            return End(invitation, AuraPartyTeleportOutcome.Cancelled);
        if (actor.CharacterId == invitation.Leader.CharacterId)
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
        && rules.Evaluate(await ReadWornAuraAsync(invitation.Leader.CharacterId, ct).ConfigureAwait(false), clock.GetUtcNow()) is { } aura
        && aura.Uid == invitation.Aura && aura.Cooldown == invitation.Cooldown;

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

    public AuraPartyTeleportInvitation? Find(CharacterId character, long townVisit) =>
        pending.Values.FirstOrDefault(invitation => invitation.Members.Any(member =>
            member.Character.CharacterId == character && member.TownVisit == townVisit));

    public bool Cancel(AuraPartyTeleportInvitation invitation) =>
        pending.TryGetValue(invitation.Party, out var current) && ReferenceEquals(current, invitation) && pending.Remove(invitation.Party);

    private bool IsInvalid(AuraPartyTeleportInvitation invitation)
    {
        if (clock.GetUtcNow() >= invitation.Deadline)
            return true;
        var party = parties.FindParty(invitation.Leader);
        // The visit, not the character, is what was invited: a replacement session or a re-entered
        // area starts a new visit, so consent given earlier does not carry over to it.
        return party.Key != invitation.Party || party.Revision != invitation.Revision || party.IsLeased
            || invitation.Members.Any(member => towns.Find(member.Character.CharacterId)
                    is not { SharesTownPresence: true } standing
                || standing.VisitId != member.TownVisit || standing.Area != invitation.Origin);
    }

    private AuraPartyTeleportDecision End(AuraPartyTeleportInvitation invitation, AuraPartyTeleportOutcome outcome)
    {
        pending.Remove(invitation.Party);
        return new(invitation, outcome);
    }

    private async ValueTask<ItemReference?> ReadWornAuraAsync(CharacterId leader, CancellationToken ct)
    {
        var slot = rules.WornAuraSlot;
        var worn = inventories.GetStore(leader, BusinessInventoryOwnership.StoreOf(slot.Space))
            .FindContainer(slot.Space);
        return worn is null ? null : await worn.GetAsync(slot.Index, ct).ConfigureAwait(false);
    }
}
