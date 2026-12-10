using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.World;

internal sealed class TreasureCityEvent(TreasureCityRuleService rules)
    : IManagedEventDeclaration, IManagedEventInfoContribution, IManagedEventActivationCheck
{
    public static ManagedEventDefinition Definition { get; } = new(10532, "treasure-city-exchange",
        new(0, "initial", false, "壕罐的财宝之城", "财宝之城",
            "单人携邀请函从暗黑城山麓进入财宝之城。击败首领获得神秘袋子，可在暗黑城活动广场向壕罐兑换。",
            "", "", null, null),
        SupportsNewSeason: false);

    public EventInfo[] ProjectInfo(EventConfiguration configuration) => [Definition.DetailedInfo(configuration, "")];

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct) => ValueTask.FromResult(
            new ManagedEventAvailability(rules.Enabled ? null : "此服务端未启用财宝之城。"));
}

internal sealed class TreasureCityExchange(TreasureCityRuleService rules, ITownDefinitionSource towns,
    IEventManagementDomainService events)
{
    internal const int NpcId = 20061;
    internal const int ShopId = 1231;
    private const byte AreaId = 2;

    internal async ValueTask<TownNpcDisplay?> ReadDisplayAsync(byte townId, byte areaId, DateTimeOffset now, CancellationToken ct)
    {
        if (!rules.Enabled || townId != TreasureCityRuleService.TownId || areaId != AreaId
            || (await towns.GetAsync(townId, ct).ConfigureAwait(false))?.AreaAt(areaId) is not { } area)
            return null;

        var path = area.MapPath.Replace('\\', '/');
        var split = path.LastIndexOf('/') + 1;
        foreach (var variant in new[] { path, path.Insert(split, "(r)"), path.Insert(split, "(f)") })
        {
            if ((await towns.GetNpcIdsAsync(variant, ct).ConfigureAwait(false)).Contains(NpcId))
                return null;
        }

        var visible = await events.IsOpenAsync<TreasureCityEvent>(now, ct).ConfigureAwait(false);
        return new(new(townId, areaId, new(560, 265) { NpcId = NpcId }, FacesLeft: true), visible);
    }
}
