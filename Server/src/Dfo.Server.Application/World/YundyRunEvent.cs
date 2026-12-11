using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.World;

internal sealed class YundyRunEvent(YundyRunRuleService rules, YundyRunTownRuleService town)
    : IManagedEventDeclaration, IManagedEventActivationCheck, IManagedEventInfoContribution, IManagedEventDynamicSurface
{
    private const int ClientEntryEventId = 270;

    public static ManagedEventDefinition Definition { get; } = new(YundyRun.ManagedEventId, "yundy-run",
        new(0, "initial", false, "勇士酷跑", "勇士酷跑", "在赛丽亚房间找川师兄入场和兑换奖励。",
            "", "", null, null), SupportsNewSeason: false);

    // A server without the run never resolves Cecil's spot from content.
    public async ValueTask<IReadOnlyList<TownNpcPlacement>> ReadTownNpcsAsync(byte townId, byte areaId, CancellationToken ct) =>
        rules.Enabled && await town.ReadPlacementAsync(townId, areaId, ct).ConfigureAwait(false) is { } cecil ? [cecil] : [];

    public EventInfo[] ProjectInfo(EventConfiguration configuration) =>
        [new(ClientEntryEventId, "", "", "", "", "", configuration.StartsAt!.Value, configuration.EndsAt!.Value, "")
        {
            HasDetail = false,
        }];

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(
        EventConfiguration configuration, bool prepareState, CancellationToken ct) =>
        ValueTask.FromResult(new ManagedEventAvailability(rules.Enabled ? null : "此服务端未启用勇士酷跑。"));
}
