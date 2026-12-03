using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.World.BossTower;

internal sealed class BossTowerEntranceEvent : IManagedEventDeclaration, IManagedEventInfoContribution
{
    public static ManagedEventDefinition Definition { get; } = new(BossTowerRuleService.ActivityId,
        "boss-tower-entrance", new(0, "permanent", true, "领主之塔", "领主之塔",
        "60级以上可挑战领主之塔；每次消耗一张入场券，不消耗疲劳。", "", "", DateTimeOffset.UnixEpoch,
        new DateTimeOffset(2037, 12, 31, 23, 59, 59, TimeSpan.FromHours(8))), SupportsNewSeason: false)
    {
        ScheduledTargets = new()
        {
            Dungeons = new(60, [BossTowerRuleService.DungeonId]),
        },
    };

    public EventInfo[] ProjectInfo(EventConfiguration c) => [Definition.DetailedInfo(c, "")];
}
