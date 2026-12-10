using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.World;

internal sealed class EpicRoadEvent : IManagedEventDeclaration, IManagedEventInfoContribution
{
    // NPC 1125 declares [open visible event] 286 in the current content.
    public static ManagedEventDefinition Definition { get; } = new(IEpicRoadDomainService.EventId, "epic-road",
        new(0, "initial", false, "史诗之路", "破碎森林", "前往祥瑞溪谷挑战破碎森林。", "", "", null, null),
        SupportsNewSeason: false);

    public EventInfo[] ProjectInfo(EventConfiguration configuration) =>
        [Definition.DetailedInfo(configuration, "") with { HasDetail = false }];
}
