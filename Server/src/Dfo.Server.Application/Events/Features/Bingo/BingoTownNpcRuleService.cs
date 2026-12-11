using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class BingoTownNpcRuleService(ITownDefinitionSource towns, ManagedEventDeploymentSwitches switches,
    IEntryPlacementRuleService rooms)
{
    internal const int NpcId = 3022;

    internal bool IsGuide(int npcId) => npcId == NpcId;
    internal bool Enabled => switches.IsEnabled(BingoEvent.Definition, ManagedEventSurface.TownNpc);

    internal async ValueTask<bool> AllowsShopAsync(byte town, byte area, bool eventOpen, CancellationToken ct) =>
        eventOpen && await rooms.IsSeriaRoomAsync(town, area, ct).ConfigureAwait(false);

    internal async ValueTask<TownNpcPlacement?> ReadPlacementAsync(byte town, byte area, CancellationToken ct)
    {
        if ((await towns.GetAsync(town, ct).ConfigureAwait(false))?.AreaAt(area) is not { Kind: TownAreaKind.Gate } target)
            return null;
        var path = target.MapPath.Replace('\\', '/');
        var nameStart = path.LastIndexOf('/') + 1;
        foreach (var variant in new[] { path, path.Insert(nameStart, "(r)"), path.Insert(nameStart, "(f)") })
            if ((await towns.GetNpcIdsAsync(variant, ct).ConfigureAwait(false)).Contains(NpcId))
                return null;
        return new(town, area, new(330, 245) { NpcId = NpcId }, FacesLeft: true);
    }
}
