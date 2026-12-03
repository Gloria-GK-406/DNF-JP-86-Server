using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.World;

internal sealed class SealedTreasureEntranceEvent : IManagedEventDeclaration, IManagedEventInfoContribution
{
    public static ManagedEventDefinition Definition { get; } = new(SealedTreasureRuleService.ActivityId,
        "sealed-treasure-entrance", new(0, "permanent", true, "封印的藏宝地", "封印的藏宝地",
        "单人探索封印，击败对应元素精灵打开通路；入场优先消耗免费导航人偶。", "", "", DateTimeOffset.UnixEpoch,
        new DateTimeOffset(2037, 12, 31, 23, 59, 59, TimeSpan.FromHours(8))), SupportsNewSeason: false)
    {
        ScheduledTargets = new()
        {
            Dungeons = new(40, [SealedTreasureRuleService.DungeonId]),
        },
    };

    public EventInfo[] ProjectInfo(EventConfiguration c) => [Definition.DetailedInfo(c, "")];
}
