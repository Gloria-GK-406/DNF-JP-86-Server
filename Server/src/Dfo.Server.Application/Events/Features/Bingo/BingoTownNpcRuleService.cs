using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Events;

internal sealed class BingoTownNpcRuleService(ITownDefinitionSource towns)
{
    internal async ValueTask<TownNpcPlacement?> ReadPlacementAsync(byte town, byte area, CancellationToken ct)
    {
        const int npcId = 3022;
        if (town != 2 || area != 0
            || (await towns.GetAsync(town, ct).ConfigureAwait(false))?.AreaAt(area) is not { Kind: TownAreaKind.Gate } target)
            return null;
        var path = target.MapPath.Replace('\\', '/');
        var nameStart = path.LastIndexOf('/') + 1;
        foreach (var variant in new[] { path, path.Insert(nameStart, "(r)"), path.Insert(nameStart, "(f)") })
            if ((await towns.GetNpcIdsAsync(variant, ct).ConfigureAwait(false)).Contains(npcId))
                return null;
        return new(town, area, new(330, 245) { NpcId = npcId }, FacesLeft: true);
    }
}
