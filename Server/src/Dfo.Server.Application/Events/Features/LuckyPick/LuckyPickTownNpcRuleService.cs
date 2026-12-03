using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Events;

internal sealed class LuckyPickTownNpcRuleService(ITownDefinitionSource towns)
{
    internal async ValueTask<TownNpcPlacement?> ReadPlacementAsync(byte townId, byte areaId, CancellationToken ct)
    {
        const int npcId = 3017;
        // The Seria gate variants disagree about the static NPC. Use a distinct event plaza
        // placement only where neither the ordinary map nor its variants contain the NPC.
        if ((townId, areaId) != (2, 2)
            || (await towns.GetAsync(townId, ct).ConfigureAwait(false))?.AreaAt(areaId) is not { } area)
            return null;

        var path = area.MapPath.Replace('\\', '/');
        var nameStart = path.LastIndexOf('/') + 1;
        foreach (var variant in new[] { path, path.Insert(nameStart, "(r)"), path.Insert(nameStart, "(f)") })
        {
            if ((await towns.GetNpcIdsAsync(variant, ct).ConfigureAwait(false)).Contains(npcId))
                return null;
        }

        return new(townId, areaId, new(1000, 245) { NpcId = npcId }, FacesLeft: false);
    }
}
