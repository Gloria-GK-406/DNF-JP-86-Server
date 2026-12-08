using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed class YundyRunTownRuleService(ITownDefinitionSource towns, IEntryPlacementRuleService entryPlacement)
{
    internal async ValueTask<TownNpcPlacement?> ReadPlacementAsync(byte townId, byte areaId, CancellationToken ct)
    {
        var town = await towns.GetAsync(townId, ct).ConfigureAwait(false);
        if (town?.AreaAt(areaId) is not { Kind: TownAreaKind.Gate } area)
            return null;

        var path = area.MapPath.Replace('\\', '/');
        var nameStart = path.LastIndexOf('/') + 1;
        foreach (var variant in new[] { path, path.Insert(nameStart, "(r)"), path.Insert(nameStart, "(f)") })
        {
            if ((await towns.GetNpcIdsAsync(variant, ct).ConfigureAwait(false)).Contains(YundyRun.ShopNpcId))
                return null;
        }

        return new(townId, areaId, new(570, 270) { NpcId = YundyRun.ShopNpcId }, FacesLeft: true);
    }

    internal bool OwnsShop(int npcId) => npcId == YundyRun.ShopNpcId;

    internal ValueTask<bool> CanAccessShopAsync(TownAreaKey area, bool eventOpen, CancellationToken ct) =>
        eventOpen ? entryPlacement.IsSeriaRoomAsync(area.TownId, area.AreaId, ct) : ValueTask.FromResult(false);
}
