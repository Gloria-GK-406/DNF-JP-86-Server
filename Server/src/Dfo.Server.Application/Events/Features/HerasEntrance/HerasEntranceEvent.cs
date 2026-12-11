using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

// Heras has no confirmed detail-string parser.
internal sealed class HerasEntranceEvent : IManagedEventDeclaration
{
    public static ManagedEventDefinition Definition { get; } = new(HerasRuleService.ScheduleEventId,
        "heras-entrance", new(0, "permanent", true, "赫拉斯研究所", "赫拉斯研究所",
        "50级以上单人挑战，每游戏日基础3次，不消耗疲劳。", "", "",
        DateTimeOffset.UnixEpoch, new DateTimeOffset(2037, 12, 31, 23, 59, 59, TimeSpan.FromHours(8))), SupportsNewSeason: false)
    {
        ControlledContent = new() { Dungeons = [HerasRuleService.Dungeon] },
        ScheduledTargets = new() { DungeonOrder = 30 },
        Calendar = [new() { HasDetail = false, CarriesNotices = false }],
    };
}
