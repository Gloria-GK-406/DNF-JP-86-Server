using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Events;

internal sealed class JewelryBattleTownNpcRuleService(JewelryBattleOptions options, ITownDefinitionSource towns)
{
    internal static TownNpcPlacement Entrance { get; } = new(2, 0,
        new(330, 339) { NpcId = JewelryBattleRuleService.NpcId }, FacesLeft: false);

    private static readonly string[] SeriaRoomVariants =
    [
        "common/(r)gate_seria.map", "common/(f)gate_seria.map",
        "town/common/(r)gate_seria.map", "town/common/(f)gate_seria.map",
    ];

    internal async ValueTask<bool> CanPlaceAsync(CancellationToken ct)
    {
        if (!options.EnableTownNpc
            || (await towns.GetAsync(Entrance.TownId, ct).ConfigureAwait(false))?.AreaAt(Entrance.AreaId)
                is not { Kind: TownAreaKind.Gate } room)
            return false;

        // An unqualified map lookup only returns NPCs shared by both regional variants.
        foreach (var path in SeriaRoomVariants.Prepend(room.MapPath))
            if ((await towns.GetNpcIdsAsync(path, ct).ConfigureAwait(false)).Contains(JewelryBattleRuleService.NpcId))
                return false;

        return true;
    }
}
