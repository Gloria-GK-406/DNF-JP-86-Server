using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;

namespace Dfo.Server.Application.Events;

internal sealed class LuckyBalloonRuleService(IDungeonDefinitionSource dungeons, IDailyResetRuleService reset,
    ITownDefinitionSource towns)
{
    private const int EntranceNpcId = 20175;

    internal async ValueTask<IReadOnlyList<TownNpcPlacement>> ReadEntranceNpcsAsync(byte townId, byte areaId, CancellationToken ct)
    {
        var town = await towns.GetAsync(townId, ct).ConfigureAwait(false);
        if (town?.AreaAt(areaId) is not { Kind: TownAreaKind.Gate } area)
            return [];

        var path = area.MapPath.Replace('\\', '/');
        var fileNameStart = path.LastIndexOf('/') + 1;
        var staticNpcs = new HashSet<int>();
        // The unqualified lookup only reports NPCs shared by both variants when the base map is absent.
        foreach (var variant in new[] { path, path.Insert(fileNameStart, "(r)"), path.Insert(fileNameStart, "(f)") })
        {
            staticNpcs.UnionWith(await towns.GetNpcIdsAsync(variant, ct).ConfigureAwait(false));
        }
        List<TownNpcPlacement> placements = [];
        if (!staticNpcs.Contains(EntranceNpcId))
            placements.Add(new(townId, areaId, new(710, 300) { NpcId = EntranceNpcId }, FacesLeft: true));
        if (!staticNpcs.Contains(LuckyBalloonEvent.ShopNpcId))
            placements.Add(new(townId, areaId, new(365, 290) { NpcId = LuckyBalloonEvent.ShopNpcId }, FacesLeft: false));
        return placements;
    }

    internal async ValueTask<bool> IsRecommendedAsync(int dungeonId, int level, CancellationToken ct) =>
        await dungeons.GetAsync(dungeonId, ct).ConfigureAwait(false) is { } dungeon
        && DungeonRecommendation.IsRecommended(dungeon, level);

    internal LuckyBalloonProgress CurrentProgress(LuckyBalloonProgress? current, DateTimeOffset at)
    {
        var day = reset.PeriodStart(at).ToOffset(IDailyResetRuleService.BusinessOffset);
        var dayStart = day.ToUnixTimeSeconds();
        var daysSinceThursday = (7 + (int)day.DayOfWeek - (int)DayOfWeek.Thursday) % 7;
        var weekStart = day.AddDays(-daysSinceThursday).ToUnixTimeSeconds();
        if (current is null) return new(dayStart, weekStart, 0, 0, 0, [0, 0, 0, 0], 0);
        if (current.Week != weekStart)
            current = current with { Week = weekStart, WeeklyClears = 0, Resets = 0, Popped = 0 };
        if (current.Day != dayStart)
            current = current with { Day = dayStart, BoxesOpened = 0, Darts = [0, 0, 0, 0] };
        return current;
    }
}
