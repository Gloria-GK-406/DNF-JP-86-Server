using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Dfo.Server.Application.World;

namespace Dfo.Server.Application.Events;

public sealed class BattleshipGraciaEvent : IManagedEventDeclaration
{
    // The dev PVF's NPC 20070 uses [open visible event] 109.
    public static ManagedEventDefinition Definition { get; } = new(109, "battleship-gracia",
        new(0, "permanent", false, "超级战舰格拉西亚", "战舰夺回",
            "从赛丽亚房间的隐秘影像装置前往战舰，依次攻克四个区域。", "", "",
            DateTimeOffset.UnixEpoch, new DateTimeOffset(2037, 12, 31, 15, 59, 59, TimeSpan.Zero)),
        SupportsNewSeason: false)
    {
        ControlledContent = new() { Dungeons = [..BattleshipGraciaRuleService.Dungeons] },
        Calendar = [new()],
    };
}
