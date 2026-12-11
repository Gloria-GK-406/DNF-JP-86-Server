using Dfo.Server.Abstractions.World;
using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class MahjongEvent(MahjongRuleService rules)
    : IManagedEventDeclaration, IManagedEventParameters, IManagedEventInfoContribution, IManagedEventActivationCheck,
      IManagedEventDynamicSurface
{
    internal const int WindowEventId = 458;

    public static ManagedEventDefinition Definition { get; } = new(MahjongDefinition.EventId, "mahjong",
        new EventConfiguration(0, "initial", false, "麻将挑战", "麻将", "在城镇参加活动，摸牌和弃牌以完成牌组。", "", "", null, null)
        {
            Parameters = MahjongRuleService.ConfigureParameters(null),
        }, SupportsNewSeason: true);

    public async ValueTask<IReadOnlyList<TownNpcPlacement>> ReadTownNpcsAsync(byte townId, byte areaId, CancellationToken ct) =>
        await rules.HasPlazaAsync(townId, areaId, ct).ConfigureAwait(false) ? [MahjongRuleService.TableAt(townId, areaId)] : [];

    public EventInfo[] ProjectInfo(EventConfiguration configuration) =>
    [
        Definition.DetailedInfo(configuration, "") with { HasDetail = false },
        Definition.DetailedInfo(configuration, "chn mahjong event window/0/0") with { EventId = WindowEventId },
    ];

    public JsonElement ConfigureParameters(JsonElement? submitted) => MahjongRuleService.ConfigureParameters(submitted);

    public JsonElement? DescribeParameters(EventConfiguration configuration) =>
        MahjongRuleService.ConfigureParameters(configuration.Parameters);

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct)
    {
        try
        {
            if (configuration.Enabled && !prepareState && configuration.State is null)
                return new("麻将活动尚未冻结本期规则。");
            var definition = await rules.LoadAsync(configuration, ct).ConfigureAwait(false);
            return new(null, prepareState ? JsonSerializer.SerializeToElement(definition) : null);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or JsonException or KeyNotFoundException)
        {
            return new(ex.Message);
        }
    }
}
