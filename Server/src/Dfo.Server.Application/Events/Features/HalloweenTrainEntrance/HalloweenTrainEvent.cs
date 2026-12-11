using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Dfo.Server.Application.World;

namespace Dfo.Server.Application.Events;

internal sealed class HalloweenTrainEvent : IManagedEventDeclaration
{
    public static ManagedEventDefinition Definition { get; } = new(2371, "halloween-train",
        new(0, "initial", false, "万圣节特快列车", "万圣节列车",
            "单人持十张邀请函入场。躲避列车、收集糖果，赛后查收邮件。", "", "", null, null),
        SupportsNewSeason: false)
    {
        ControlledContent = new() { Dungeons = [HalloweenTrainRuleService.DungeonId] },
        Calendar = [new()],
    };
}
