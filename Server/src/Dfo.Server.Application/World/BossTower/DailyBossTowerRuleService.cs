using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Data.Game;

namespace Dfo.Server.Application.World.BossTower;

internal sealed record DailyBossTowerRewardRules(int ClearFragments)
{
    internal const int FirstTicketClear = 5;
    internal const int LastTicketClear = 10;
    internal const int FragmentItemId = 2749094;

    internal static bool GrantsTicketAt(int clears) => clears is FirstTicketClear or LastTicketClear;
}

internal sealed class DailyBossTowerRuleService(IDungeonDefinitionSource dungeons, IBossTowerRuleService tower,
    ITownDefinitionSource towns)
{
    internal static TownNpcPlacement EventNpc { get; } = new(2, 9, new(530, 182) { NpcId = 20117 }, FacesLeft: true);

    internal int TicketItemId => tower.TicketItemId;

    internal async ValueTask<bool> CanPlaceEventNpcAsync(CancellationToken ct)
    {
        var area = (await towns.GetAsync(EventNpc.TownId, ct).ConfigureAwait(false))?.AreaAt(EventNpc.AreaId);
        if (area is null)
            return false;

        var map = area.MapPath;
        var split = map.LastIndexOf('/') + 1;
        foreach (var path in new[] { map, map.Insert(split, "(r)"), map.Insert(split, "(f)") })
            if ((await towns.GetNpcIdsAsync(path, ct).ConfigureAwait(false)).Contains(EventNpc.Position.NpcId))
                return false;
        return true;
    }

    internal async ValueTask<bool> IsRecommendedAsync(int dungeonId, int level, CancellationToken ct)
    {
        var definition = await dungeons.GetAsync(dungeonId, ct).ConfigureAwait(false);
        return definition is not null && DungeonRecommendation.IsRecommended(definition, level)
            && level >= (await tower.DefinitionAsync(ct).ConfigureAwait(false)).Admission.MinimumRequiredLevel;
    }
}
