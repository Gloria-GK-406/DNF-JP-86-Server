using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;

namespace Dfo.Server.Application.Events;

internal sealed class EpicRoadEvent : IManagedEventDeclaration
{
    // NPC 1125 declares [open visible event] 286 in the current content.
    public static ManagedEventDefinition Definition { get; } = new(IEpicRoadDomainService.EventId, "epic-road",
        new(0, "initial", false, "史诗之路", "破碎森林", "前往祥瑞溪谷挑战破碎森林。", "", "", null, null),
        SupportsNewSeason: false)
    {
        ControlledContent = new()
        {
            Dungeons = [IEpicRoadDomainService.DungeonId],
            Towns = [IEpicRoadDomainService.TownId],
        },
        Calendar = [new() { HasDetail = false }],
    };
}
