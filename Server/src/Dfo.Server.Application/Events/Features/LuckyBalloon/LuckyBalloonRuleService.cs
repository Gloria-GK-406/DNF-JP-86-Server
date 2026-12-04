using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.World;

namespace Dfo.Server.Application.Events;

internal sealed class LuckyBalloonRuleService(IDungeonDefinitionSource dungeons, IDailyResetRuleService reset)
{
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
            current = current with { Day = dayStart, DailyClears = 0, Darts = [0, 0, 0, 0] };
        return current;
    }
}
