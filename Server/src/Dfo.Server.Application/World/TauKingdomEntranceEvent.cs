using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.World;

internal sealed class TauKingdomEntranceEvent : IManagedEventDeclaration
{
    public static ManagedEventDefinition Definition { get; } = new(2215,
        "tau-kingdom-entrance", new(0, "permanent", true, "牛头怪乐园", "牛头怪乐园",
        "单人牛头怪乐园，每次入场消耗一张通行证。", "", "",
        DateTimeOffset.UnixEpoch, new DateTimeOffset(2037, 12, 31, 23, 59, 59, TimeSpan.FromHours(8))), SupportsNewSeason: false)
    {
        ControlledContent = new() { Dungeons = [TauKingdomRuleService.DungeonId] },
        ScheduledTargets = new()
        {
            Dungeons = new(20, [TauKingdomRuleService.DungeonId]),
        },
        // ClientStatic: the generic event parser requires tag/int/int. Admission checks the event ID only.
        Calendar = [new() { LinkKey = "taukingdom/0/0" }, SharedEntranceEventInfo.Marker],
    };
}
