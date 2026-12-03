using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.World;

internal sealed class GoldSilverHornEntranceEvent : IManagedEventDeclaration, IManagedEventInfoContribution
{
    public static ManagedEventDefinition Definition { get; } = new(GoldSilverHornRuleService.ActivityId,
        "gold-silver-horn-entrance", new(0, "permanent", true, "新·金角银角", "新·金角银角",
        "单人挑战金角银角；免费入场，次数按本服日切刷新。", "", "", DateTimeOffset.UnixEpoch,
        new DateTimeOffset(2037, 12, 31, 23, 59, 59, TimeSpan.FromHours(8))), SupportsNewSeason: false)
    {
        ScheduledTargets = new()
        {
            Dungeons = new(50, [GoldSilverHornRuleService.Dungeon]),
        },
    };

    public EventInfo[] ProjectInfo(EventConfiguration c) => [Definition.DetailedInfo(c, "")];
}
