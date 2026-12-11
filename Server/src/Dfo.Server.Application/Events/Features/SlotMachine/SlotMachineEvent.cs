using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class SlotMachineEvent(SlotMachineRuleService rules, SlotMachineTownNpcRuleService town)
    : IManagedEventDeclaration, IManagedEventActivationCheck, IManagedEventDynamicSurface
{
    public static ManagedEventDefinition Definition { get; } = new(SlotMachineActivity.EventId, "slot-machine",
        new(0, "initial", false, "疯狂拼图玩转袖珍罐", "好运袖珍罐", "开始拼图后点击组合图案，奖励通过邮箱领取。",
            "", "", null, null), SupportsNewSeason: true)
    {
        Deployment = new("SlotMachine") { SwitchedSurfaces = [ManagedEventSurface.TownNpc] },
        Calendar = [new() { HasDetail = false }],
    };

    public async ValueTask<IReadOnlyList<TownNpcPlacement>> ReadTownNpcsAsync(byte townId, byte areaId, CancellationToken ct) =>
        await town.ReadPlacementAsync(townId, areaId, ct).ConfigureAwait(false) is { } machine ? [machine] : [];

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct) => rules.CheckAvailabilityAsync(configuration, prepareState, ct);
}
