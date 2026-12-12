using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

// A21 filters SAO entrances unless EVENT_INFO contains this activity.
internal sealed class SaoTowerEntranceEvent : IManagedEventDeclaration
{
    public static ManagedEventDefinition Definition { get; } = new(214,
        "sao-tower-entrance", new(0, "initial", false, "艾恩葛朗特", "SAO塔", "SAO塔入口，玩法尚未实现。", "", "", null, null), SupportsNewSeason: false)
    {
        Calendar = [new() { LinkKey = "sao aincrad event/0/0" }],
    };
}
