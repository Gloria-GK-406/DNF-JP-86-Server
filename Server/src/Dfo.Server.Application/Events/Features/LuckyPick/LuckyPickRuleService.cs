using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class LuckyPickRuleService(IDungeonDefinitionSource dungeons, ILuckyPickProgressContentSource content)
{
    internal async ValueTask<bool> IsRecommendedAsync(int dungeonId, int level, CancellationToken ct) =>
        await dungeons.GetAsync(dungeonId, ct).ConfigureAwait(false) is { } dungeon
        && DungeonRecommendation.IsRecommended(dungeon, level);

    internal LuckyPickRecommendedProgress? ProjectProgress(LuckyPickRules rules, DateOnly day, int clears) =>
        rules.EarnedChances && content.HasRecommendedClearMilestones
            ? new(clears, clears >= rules.ClearLimit(day))
            : null;
}
