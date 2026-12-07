using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class PhantomAnvilEvent(PhantomAnvilRuleService rules) : IManagedEventDeclaration,
    IManagedEventActivationCheck
{
    internal static TownNpcPlacement Entrance { get; } = new(2, 2, new(1855, 203) { NpcId = 367 }, FacesLeft: true);

    public static ManagedEventDefinition Definition { get; } = new(2453, "phantom-anvil",
        new(0, "initial", false, "幻影强化铁砧", "幻影铁砧", "在暗黑城活动广场使用幻影强化铁砧。", "", "", null, null),
        SupportsNewSeason: true);

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration, bool prepareState,
        CancellationToken ct) => ValueTask.FromResult(new ManagedEventAvailability(
            rules.Enabled ? null : "当前服务未启用幻影强化候选。"));
}
