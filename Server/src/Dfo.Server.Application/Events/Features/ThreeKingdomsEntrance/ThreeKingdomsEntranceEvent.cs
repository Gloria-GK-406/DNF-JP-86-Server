using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Data.Events;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.World;

namespace Dfo.Server.Application.Events;

internal sealed class ThreeKingdomsEntranceEvent : IManagedEventDeclaration
{
    private const string Title = "三国副本";
    // Dedicated PVF visibility key. The old content uses 2285 for both Zhuge Liang and Kronos.
    internal const int NpcVisibilityEventId = 4115;
    public static ManagedEventDefinition Definition { get; } = new(2285, "three-kingdoms-dungeons",
        new(0, "first", false, Title, Title, "50级开放。公会模式可单人挑战，组队时须为同公会。", "", "",
            null, null), SupportsNewSeason: false)
    {
        ControlledContent = new() { Dungeons = [..ThreeKingdomsDungeonRuleService.DungeonIds] },
        Calendar = [ManagedEventCalendarRow.Marker(NpcVisibilityEventId)],
    };

    // The static Seria NPC queries presence of this identity. The client inserts detail-less rows too.
}
