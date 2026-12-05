using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.World.BossTower;

internal sealed class DailyBossTowerEvent(DailyBossTowerRewardRules rewards)
    : IManagedEventDeclaration, IManagedEventInfoContribution
{
    // The activity NPC's PVF visibility tag uses this ID.
    public static ManagedEventDefinition Definition { get; } = new(DailyBossTowerTicketProgress.EventId, "daily-boss-tower",
        new(0, "initial", false, "每日首领塔", "每日首领塔",
            "达到领主之塔入场等级后，当天通关推荐普通地下城 5、10 次，可在活动页各领取一张邀请函。", "", "", null, null),
        SupportsNewSeason: false);

    public EventInfo[] ProjectInfo(EventConfiguration configuration) =>
    [
        Definition.DetailedInfo(configuration with
        {
            Description = $"{configuration.Description}当天首次打通领主之塔可通过邮件获得 {rewards.ClearFragments} 个强韧的亡灵碎片。"
        }, "")
    ];
}
