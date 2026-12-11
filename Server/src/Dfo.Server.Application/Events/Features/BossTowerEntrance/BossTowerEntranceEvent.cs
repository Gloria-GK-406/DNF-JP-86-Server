using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Dfo.Server.Application.World.BossTower;

namespace Dfo.Server.Application.Events;

internal sealed class BossTowerEntranceEvent : IManagedEventDeclaration
{
    public static ManagedEventDefinition Definition { get; } = new(2329,
        "boss-tower-entrance", new(0, "permanent", true, "领主之塔", "领主之塔",
        "60级以上可挑战领主之塔；每次消耗一张入场券，不消耗疲劳。", "", "", DateTimeOffset.UnixEpoch,
        new DateTimeOffset(2037, 12, 31, 23, 59, 59, TimeSpan.FromHours(8))), SupportsNewSeason: false)
    {
        ControlledContent = new() { Dungeons = [BossTowerRuleService.DungeonId] },
        ScheduledTargets = new() { DungeonOrder = 60 },
        Calendar = [new()],
    };
}
