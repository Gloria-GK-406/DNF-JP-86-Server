using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Characters;

// Identity 1 is the unlimited fatigue slot of the 70 server (CEventManager); A21 is only known to list it.
internal sealed class UnlimitedFatigueEvent : IManagedEventDeclaration, IManagedEventInfoContribution
{
    internal const int ActivityId = 1;
    public static ManagedEventDefinition Definition { get; } = new(ActivityId, "unlimited-fatigue",
        new(0, "initial", false, "无限疲劳值", "免疲劳",
            "活动期间进图、换房及竞技地下城每轮不扣疲劳；零疲劳也可进入，结束后恢复扣除。", "", "", null, null),
        SupportsNewSeason: false);

    public EventInfo[] ProjectInfo(EventConfiguration c) => [Definition.DetailedInfo(c, "")];
}
