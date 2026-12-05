using System.Collections.Immutable;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class BeanstalkEvent : IManagedEventDeclaration, IManagedEventInfoContribution
{
    public static ManagedEventDefinition Definition { get; } = new(2334, "beanstalk",
        new(0, "initial", false, "勇士与魔豆", "勇士与魔豆",
            "通关推荐地下城收集魔豆藤叶，合成药剂培育豆藤。成熟后单人挑战巨人之足，收集金蛋换奖。",
            "", "", null, null), SupportsNewSeason: true);

    public EventInfo[] ProjectInfo(EventConfiguration configuration) =>
        [Definition.DetailedInfo(configuration, "") with
        {
            // A21 reads the first word as the potion template and the third as the dungeon ID.
            ClientParameters = ImmutableArray.Create<uint>(BeanstalkRuleService.PotionId, 0, BeanstalkRuleService.DungeonId,
                0, 0, 0, 0, 0, 0, 0, 0, 0),
        }];
}
