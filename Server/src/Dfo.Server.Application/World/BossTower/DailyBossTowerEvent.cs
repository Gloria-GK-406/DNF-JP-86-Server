using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.World.BossTower;

internal sealed class DailyBossTowerEvent(DailyBossTowerRewardRules rewards)
    : IManagedEventDeclaration, IManagedEventInfoContribution
{
    // Local calendar identity. The native event's ID is not established.
    public static ManagedEventDefinition Definition { get; } = new(20533, "daily-boss-tower",
        new(0, "initial", false, "每日首领塔", "每日首领塔",
            "达到领主之塔入场等级后，当天通关推荐普通地下城第 5、10 次各可获得一张邀请函。", "", "", null, null),
        SupportsNewSeason: false);

    public EventInfo[] ProjectInfo(EventConfiguration configuration) =>
    [
        Definition.DetailedInfo(configuration with
        {
            Description = $"{configuration.Description}当天首次打通领主之塔可获得 {rewards.ClearFragments} 个强韧的亡灵碎片。奖励通过邮件发放。"
        }, "")
    ];
}
