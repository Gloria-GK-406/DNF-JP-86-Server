using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.World;

// A21 filters SAO entrances unless EVENT_INFO contains this activity.
internal sealed class SaoTowerEntranceEvent : IManagedEventDeclaration, IManagedEventInfoContribution
{
    public static ManagedEventDefinition Definition { get; } = new(SaoTowerRuleService.ActivityId,
        "sao-tower-entrance", new(0, "initial", false, "艾恩葛朗特", "SAO塔", "SAO塔入口，玩法尚未实现。", "", "", null, null), SupportsNewSeason: false);

    public EventInfo[] ProjectInfo(EventConfiguration c) => [Definition.DetailedInfo(c, "sao aincrad event/0/0")];
}
