using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.World;

internal sealed class TreasureCityExchangeEvent : IManagedEventDeclaration
{
    public static ManagedEventDefinition Definition { get; } = new(10532, "treasure-city-exchange",
        new(0, "initial", false, "Treasure City Exchange", "Treasure City Exchange", "", "", "", null, null),
        SupportsNewSeason: false);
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

        var visible = await events.IsOpenAsync<TreasureCityExchangeEvent>(now, ct).ConfigureAwait(false);
        return new(new(townId, areaId, new(560, 265) { NpcId = NpcId }, FacesLeft: true), visible);
    }
}
