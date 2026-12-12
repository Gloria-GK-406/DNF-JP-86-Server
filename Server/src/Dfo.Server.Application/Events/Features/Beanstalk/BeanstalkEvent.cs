using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class BeanstalkEvent(BeanstalkRuleService rules) : IManagedEventDeclaration, IManagedEventDynamicSurface
{
    public static ManagedEventDefinition Definition { get; } = new(2334, "beanstalk",
        new(0, "initial", false, "勇士与魔豆", "勇士与魔豆",
            "通关推荐地下城收集魔豆藤叶，合成药剂培育豆藤。成熟后单人挑战巨人之足，收集金蛋换奖。",
            "", "", null, null), SupportsNewSeason: true)
    {
        Calendar = [new()],
    };

    public EventInfo[] ProjectCalendar(EventConfiguration configuration, EventInfo[] declared) =>
        [declared[0] with { Beanstalk = rules.CalendarFacts() }];
}
