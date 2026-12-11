using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.World;

internal sealed class MoroLaboratoryEvent : IManagedEventDeclaration
{
    public static ManagedEventDefinition Definition { get; } = new(MoroLaboratory.EventId, "moro-laboratory",
        new(0, "permanent", false, "疯狂实验室", "疯狂实验室", "30级起，守住疫苗实验塔。", "", "",
            null, null), SupportsNewSeason: false)
    {
        ControlledContent = new() { Dungeons = [MoroLaboratory.DungeonId] },
        ScheduledTargets = new() { Dungeons = new(70, [MoroLaboratory.DungeonId]) },
        TownNpcs = [new(MoroLaboratoryRuleService.EntranceNpc)],
        Deployment = new("MoroLaboratory") { SwitchedSurfaces = [ManagedEventSurface.TownNpc] },
    };
}
