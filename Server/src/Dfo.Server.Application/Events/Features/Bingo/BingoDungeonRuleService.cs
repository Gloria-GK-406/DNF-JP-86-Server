using Dfo.Server.Abstractions.Content;
using Dfo.Server.Application.World;

namespace Dfo.Server.Application.Events;

internal sealed class BingoDungeonRuleService(IDungeonDefinitionSource dungeons)
{
    public async ValueTask<bool> IsRecommendedAsync(int dungeonId, int level, CancellationToken ct) =>
        await dungeons.GetAsync(dungeonId, ct) is { } dungeon && DungeonRecommendation.IsRecommended(dungeon, level);
}
