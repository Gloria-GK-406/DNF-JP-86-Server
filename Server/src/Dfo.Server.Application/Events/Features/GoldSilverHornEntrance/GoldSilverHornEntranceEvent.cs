using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Dfo.Server.Application.World;

namespace Dfo.Server.Application.Events;

internal sealed class GoldSilverHornEntranceEvent : IManagedEventDeclaration
{
    public static ManagedEventDefinition Definition { get; } = new(2332,
        "gold-silver-horn-entrance", new(0, "permanent", true, "新·金角银角", "新·金角银角",
        "单人挑战金角银角；免费入场，次数按本服日切刷新。", "", "", DateTimeOffset.UnixEpoch,
        new DateTimeOffset(2037, 12, 31, 23, 59, 59, TimeSpan.FromHours(8))), SupportsNewSeason: false)
    {
        ControlledContent = new() { Dungeons = [GoldSilverHornRuleService.Dungeon] },
        ScheduledTargets = new() { DungeonOrder = 50 },
        Calendar = [new()],
    };
}
