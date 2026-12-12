using System.Text.Json;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class BingoEvent(BingoNativeRuleService nativeRules, BingoRuleService rules, BingoTownNpcRuleService town)
    : IManagedEventDeclaration, IManagedEventParameters, IManagedEventActivationCheck,
      IManagedEventDynamicSurface
{
    public static ManagedEventDefinition Definition { get; } = new(9696, "bingo",
        new(0, "initial", false, "数字揭秘赢好礼", "数字揭秘赢好礼", "在活动图标打开数字棋盘。", "", "", null, null)
        { Parameters = BingoRuleService.DefaultParameters }, SupportsNewSeason: true)
    {
        Calendar = [new(), ManagedEventCalendarRow.Marker(NativeHudEventId)],
        // The board's shop is reached through this NPC, so it follows the event once the GM has configured it.
        TownNpcsAwaitConfiguration = true,
    };

    public async ValueTask<IReadOnlyList<TownNpcPlacement>> ReadTownNpcsAsync(byte townId, byte areaId, CancellationToken ct) =>
        await town.ReadPlacementAsync(townId, areaId, ct).ConfigureAwait(false) is { } guide ? [guide] : [];

    private const int NativeHudEventId = 106;

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct) => nativeRules.CheckAvailabilityAsync(ct);

    public JsonElement ConfigureParameters(JsonElement? submitted) => rules.Configure(submitted);

    public JsonElement? DescribeParameters(EventConfiguration configuration) => rules.Describe(configuration);
}
