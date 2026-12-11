using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

public sealed class RoundTableEntranceEvent : IManagedEventDeclaration
{
    private const string Title = "圆桌骑士";

    public static ManagedEventDefinition Definition { get; } = new(10001, "round-table-dungeons",
        new(0, "first", false, Title, Title, "50级开放。公会路线需要至少两名同公会队员。", "", "", null, null),
        SupportsNewSeason: false)
    {
        ControlledContent = new()
        {
            Dungeons = [..RoundTableDungeonRuleService.NormalRoute, ..RoundTableDungeonRuleService.GuildRoute],
            Towns = [RoundTableDungeonRuleService.ResearchTown],
        },
        TownNpcs = [new(RoundTableDungeonRuleService.EntranceNpc)],
        Deployment = new("RoundTable") { SwitchedSurfaces = [ManagedEventSurface.TownNpc] },
        Calendar = [new() { HasDetail = false, CarriesNotices = false }],
    };
}
