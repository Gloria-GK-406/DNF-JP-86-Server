using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.World;

public sealed class SouthernDaleEntranceEvent(ISouthernDaleRuleService rules) : IManagedEventDeclaration, IManagedEventInfoContribution
{
    public const int ActivityId = 2330;

    public static ManagedEventDefinition Definition { get; } = new(ActivityId,
        "southern-dale-entrance", new(0, "permanent", true, "南部溪谷", "南部溪谷",
        "每次入场消耗一张神秘邀请函，通关获得封印钥匙。", "", "", DateTimeOffset.UnixEpoch,
        new DateTimeOffset(2037, 12, 31, 23, 59, 59, TimeSpan.FromHours(8))), SupportsNewSeason: false)
    {
        ScheduledTargets = new()
        {
            Dungeons = new(10, [SouthernDaleRuleService.DungeonId]),
            Quests = new(10, [ISouthernDaleQuestDomainService.QuestId]),
        },
    };

    public EventInfo[] ProjectInfo(EventConfiguration c) =>
        [Definition.DetailedInfo(c, rules.ActivityLink), SharedEntranceEventInfo.Project(c)];
}
