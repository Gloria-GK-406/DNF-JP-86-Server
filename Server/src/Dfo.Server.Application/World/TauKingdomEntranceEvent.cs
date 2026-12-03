using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.World;

internal sealed class TauKingdomEntranceEvent(ITauKingdomRuleService rules) : IManagedEventDeclaration, IManagedEventInfoContribution
{
    public static ManagedEventDefinition Definition { get; } = new(TauKingdomRuleService.ActivityId,
        "tau-kingdom-entrance", new(0, "permanent", true, "牛头怪乐园", "牛头怪乐园",
        "单人牛头怪乐园，每次入场消耗一张通行证。", "", "",
        DateTimeOffset.UnixEpoch, new DateTimeOffset(2037, 12, 31, 23, 59, 59, TimeSpan.FromHours(8))), SupportsNewSeason: false)
    {
        ScheduledTargets = new()
        {
            Dungeons = new(20, [TauKingdomRuleService.DungeonId]),
        },
    };

    public EventInfo[] ProjectInfo(EventConfiguration c) =>
        [Definition.DetailedInfo(c, rules.ActivityLink), SharedEntranceEventInfo.Project(c)];
}
