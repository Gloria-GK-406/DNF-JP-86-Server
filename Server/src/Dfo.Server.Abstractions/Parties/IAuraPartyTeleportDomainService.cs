using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Parties;

namespace Dfo.Server.Abstractions.Parties;

/// <param name="TownVisit">
/// The town visit the member stood in when invited. A later session of the same character, or a
/// return to the area after leaving it, is a different visit and voids the invitation.
/// </param>
public sealed record AuraPartyTeleportMember(PartyCharacterSnapshot Character, byte Slot, long TownVisit, bool Accepted);

/// <param name="Aura">The worn aura that opened the invitation; completion requires that same aura.</param>
public sealed record AuraPartyTeleportInvitation(
    PartyKey Party, long Revision, PartyCharacterSnapshot Leader, byte LeaderSlot,
    TownAreaKey Origin, GuildPartyTeleportTarget Target, ItemIdentity? Aura, TimeSpan Cooldown,
    DateTimeOffset Deadline, IReadOnlyList<AuraPartyTeleportMember> Members);

public enum AuraPartyTeleportOutcome { Waiting, Ready, Declined, Cancelled }

public sealed record AuraPartyTeleportDecision(AuraPartyTeleportInvitation Invitation, AuraPartyTeleportOutcome Outcome);

public interface IAuraPartyTeleportDomainService
{
    ValueTask<AuraPartyTeleportInvitation?> OpenAsync(PartyCharacterSnapshot leader,
        GuildPartyTeleportTarget target, GuildPartyTeleportPlan plan, CancellationToken ct);
    AuraPartyTeleportDecision? Respond(PartyCharacterSnapshot actor, bool accept);
    ValueTask<bool> CanCompleteAsync(AuraPartyTeleportInvitation invitation, CancellationToken ct);
    void StartCooldown(AuraPartyTeleportInvitation invitation);
    IReadOnlyList<AuraPartyTeleportInvitation> RemoveInvalid();

    /// <summary>The pending invitation that invited <paramref name="character"/> on this town visit, or null.</summary>
    AuraPartyTeleportInvitation? Find(CharacterId character, long townVisit);

    /// <summary>Withdraws the invitation if it is still the pending one of its party; false when it already ended.</summary>
    bool Cancel(AuraPartyTeleportInvitation invitation);
}
