using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Events;

internal sealed class SlotMachineTownNpcRuleService(ITownDefinitionSource towns)
{
    internal async ValueTask<TownNpcPlacement?> ReadPlacementAsync(byte townId, byte areaId, CancellationToken ct)
    {
        const int npcId = 20188;
        if ((await towns.GetAsync(townId, ct).ConfigureAwait(false))?.AreaAt(areaId) is not { Kind: TownAreaKind.Gate } area)
            return null;

        var path = area.MapPath.Replace('\\', '/');
        var nameStart = path.LastIndexOf('/') + 1;
        foreach (var variant in new[] { path, path.Insert(nameStart, "(r)"), path.Insert(nameStart, "(f)") })
        {
            if ((await towns.GetNpcIdsAsync(variant, ct).ConfigureAwait(false)).Contains(npcId))
                return null;
        }

        return new(townId, areaId, new(100, 245) { NpcId = npcId }, FacesLeft: false);
    }
}
