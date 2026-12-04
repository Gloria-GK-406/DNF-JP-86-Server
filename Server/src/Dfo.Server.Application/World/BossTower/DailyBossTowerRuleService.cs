using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World.BossTower;

namespace Dfo.Server.Application.World.BossTower;

internal sealed record DailyBossTowerRewardRules(int ClearFragments)
{
    internal const int FirstTicketClear = 5;
    internal const int LastTicketClear = 10;
    internal const int FragmentItemId = 2749094;

    internal static bool GrantsTicketAt(int clears) => clears is FirstTicketClear or LastTicketClear;
}

internal sealed class DailyBossTowerRuleService(IDungeonDefinitionSource dungeons, IBossTowerRuleService tower)
{
    internal int TicketItemId => tower.TicketItemId;

    internal async ValueTask<bool> IsRecommendedAsync(int dungeonId, int level, CancellationToken ct)
    {
        var definition = await dungeons.GetAsync(dungeonId, ct).ConfigureAwait(false);
        return definition is not null && DungeonRecommendation.IsRecommended(definition, level)
            && level >= (await tower.DefinitionAsync(ct).ConfigureAwait(false)).Admission.MinimumRequiredLevel;
    }
}
