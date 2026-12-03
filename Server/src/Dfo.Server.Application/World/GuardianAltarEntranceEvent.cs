using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.World;

internal sealed class GuardianAltarEntranceEvent : IManagedEventDeclaration, IManagedEventInfoContribution
{
    public static ManagedEventDefinition Definition { get; } = new(GuardianAltarRuleService.ActivityId,
        "guardian-altar-entrance", new(0, "permanent", true, "守护者祭坛", "守护者祭坛",
        "50级以上单人挑战守护者祭坛，每日补充3次免费挑战，不消耗疲劳。", "", "", DateTimeOffset.UnixEpoch,
        new DateTimeOffset(2037, 12, 31, 23, 59, 59, TimeSpan.FromHours(8))), SupportsNewSeason: false)
    {
        ScheduledTargets = new()
        {
            // A21 uses common schedule category 4, content 10 for the entrance.
            Activities = new(10, [(4, 10)]),
        },
    };

    public EventInfo[] ProjectInfo(EventConfiguration c) => [Definition.DetailedInfo(c, "")];
}
