using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Application.World.BossTower;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class DailyBossTowerEvent(DailyBossTowerRuleService rules)
    : IManagedEventDeclaration, IManagedEventDynamicSurface
{
    // The activity NPC's PVF visibility tag uses this ID.
    public static ManagedEventDefinition Definition { get; } = new(DailyBossTowerTicketProgress.EventId, "daily-boss-tower",
        new(0, "initial", false, "每日首领塔", "每日首领塔",
            DailyBossTowerRuleService.TicketEligibilityDescription, "", "", null, null),
        SupportsNewSeason: false)
    {
        TownNpcs = [new(DailyBossTowerRuleService.EventNpc)],
        Deployment = new("DailyBossTower") { SwitchedSurfaces = [ManagedEventSurface.TownNpc] },
        Calendar = [new()],
    };

    public EventInfo[] ProjectCalendar(EventConfiguration configuration, EventInfo[] declared) =>
        [declared[0] with
        {
            Description = $"{configuration.Description}当天首次打通领主之塔可通过邮件获得 {rules.TowerCompletionReward.Count} 个强韧的亡灵碎片。",
        }];
}
