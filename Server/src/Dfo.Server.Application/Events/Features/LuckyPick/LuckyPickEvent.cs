using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class LuckyPickEvent(LuckyPickRuleService rules)
    : IManagedEventDeclaration, IManagedEventInfoContribution, IManagedEventActivationCheck
{
    // The Seria gate variants disagree about this NPC, so the event plaza hosts its own placement.
    internal static TownNpcPlacement Entrance { get; } = new(2, 2, new(1000, 245) { NpcId = 3017 }, FacesLeft: false);

    public static ManagedEventDefinition Definition { get; } = new(LuckyPickActivity.EventId, "lucky-pick",
        new(0, "initial", false, "幸运抽签", "幸运抽签", "每天翻开隐藏奖格，奖励送到当前角色的邮箱。",
            "", "", null, null), SupportsNewSeason: true)
    {
        TownNpcs = [new(Entrance)],
        Deployment = new("LuckyPick") { SwitchedSurfaces = [ManagedEventSurface.TownNpc] },
    };

    public EventInfo[] ProjectInfo(EventConfiguration c) => [Definition.DetailedInfo(c, "")];

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(
        EventConfiguration configuration, bool prepareState, CancellationToken ct) =>
        rules.CheckAvailabilityAsync(configuration, prepareState, ct);
}
