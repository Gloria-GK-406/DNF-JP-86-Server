using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.World;

// Heras has no confirmed detail-string parser.
internal sealed class HerasEntranceEvent : IManagedEventDeclaration, IManagedEventInfoContribution
{
    public static ManagedEventDefinition Definition { get; } = new(HerasRuleService.ActivityId,
        "heras-entrance", new(0, "permanent", true, "赫拉斯研究所", "赫拉斯研究所",
        "50级以上单人挑战，每游戏日基础3次，不消耗疲劳。", "", "",
        DateTimeOffset.UnixEpoch, new DateTimeOffset(2037, 12, 31, 23, 59, 59, TimeSpan.FromHours(8))), SupportsNewSeason: false)
    {
        ScheduledTargets = new()
        {
            Dungeons = new(30, [HerasRuleService.Dungeon]),
        },
    };

    public EventInfo[] ProjectInfo(EventConfiguration c) =>
        [new(Definition.EventId, "", "", "", "", "", c.StartsAt!.Value, c.EndsAt!.Value, "") { HasDetail = false }];
}
