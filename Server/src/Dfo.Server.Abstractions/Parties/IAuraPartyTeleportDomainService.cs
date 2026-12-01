using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Parties;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Parties;

public sealed record AuraPartyTeleportMember(SelectedSessionIdentity Session, byte Slot, bool Accepted);

public sealed record AuraPartyTeleportInvitation(
    PartyKey Party, long Revision, SelectedSessionIdentity Leader, byte LeaderSlot,
    TownAreaKey Origin, GuildPartyTeleportTarget Target, ItemIdentity Aura, TimeSpan Cooldown,
    DateTimeOffset Deadline, IReadOnlyList<AuraPartyTeleportMember> Members);

public enum AuraPartyTeleportOutcome { Waiting, Ready, Declined, Cancelled }

public sealed record AuraPartyTeleportDecision(AuraPartyTeleportInvitation Invitation, AuraPartyTeleportOutcome Outcome);

public interface IAuraPartyTeleportDomainService
{
    ValueTask<AuraPartyTeleportInvitation?> OpenAsync(SelectedSessionIdentity leader,
        GuildPartyTeleportTarget target, GuildPartyTeleportPlan plan, CancellationToken ct);
    AuraPartyTeleportDecision? Respond(SelectedSessionIdentity actor, bool accept);
    ValueTask<bool> CanCompleteAsync(AuraPartyTeleportInvitation invitation, CancellationToken ct);
    void StartCooldown(AuraPartyTeleportInvitation invitation);
    IReadOnlyList<AuraPartyTeleportInvitation> RemoveInvalid();
}
