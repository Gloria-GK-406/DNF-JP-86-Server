using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Events;

internal sealed class FishingTownNpcRuleService(ITownDefinitionSource towns, ManagedEventDeploymentSwitches switches,
    FishingRuleService rules)
{
    internal const int VisibilityEventId = 2155;
    internal const byte TownId = 2;
    internal const byte AreaId = 2;
    private const int PondNpcId = 20205;
    internal const int MerchantNpcId = 20204;
    internal const int MerchantShopId = 101215;

    internal bool Enabled => switches.IsEnabled(FishingEvent.Definition, ManagedEventSurface.TownNpc);

    internal async ValueTask<IReadOnlyList<TownNpcPlacement>> ReadPlacementsAsync(byte townId, byte areaId, CancellationToken ct)
    {
        if (!Enabled || (townId, areaId) != (TownId, AreaId)
            || (await towns.GetAsync(townId, ct).ConfigureAwait(false))?.AreaAt(areaId) is not { } area)
            return [];

        var path = area.MapPath.Replace('\\', '/');
        var nameStart = path.LastIndexOf('/') + 1;
        var staticNpcs = new HashSet<int>();
        foreach (var variant in new[] { path, path.Insert(nameStart, "(r)"), path.Insert(nameStart, "(f)") })
            staticNpcs.UnionWith(await towns.GetNpcIdsAsync(variant, ct).ConfigureAwait(false));

        List<TownNpcPlacement> placements = [];
        if (!staticNpcs.Contains(PondNpcId))
            placements.Add(new(townId, areaId, new(2050, 240) { NpcId = PondNpcId }, FacesLeft: false));
        if (rules.Native && !staticNpcs.Contains(MerchantNpcId))
            placements.Add(new(townId, areaId, new(1940, 240) { NpcId = MerchantNpcId }, FacesLeft: false));
        return placements;
    }
}
