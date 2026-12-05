using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.World;

internal sealed class HalloweenTrainEvent : IManagedEventDeclaration, IManagedEventInfoContribution
{
    public static ManagedEventDefinition Definition { get; } = new(2371, "halloween-train",
        new(0, "initial", false, "万圣节特快列车", "万圣节列车",
            "单人持十张邀请函入场。躲避列车、收集糖果，赛后查收邮件。", "", "", null, null),
        SupportsNewSeason: false);

    public EventInfo[] ProjectInfo(EventConfiguration configuration) =>
        [Definition.DetailedInfo(configuration, string.Empty)];
}
