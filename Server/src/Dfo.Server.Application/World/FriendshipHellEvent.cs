using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.World;

internal sealed class FriendshipHellEvent(IHellDungeonEntryRuleService rules)
    : IManagedEventDeclaration, IManagedEventInfoContribution, IManagedEventActivationCheck
{
    public static ManagedEventDefinition Definition { get; } = new(2526, "friendship-hell",
        new(0, "initial", false, "友情深渊", "友情深渊",
            "从地图选择界面挑战深渊。可用8枚活动硬币入场，组队时硬币和邀请函减半（向上取整）。组队击败深渊敌人并完成副本结算后，每人获得1枚硬币。", "", "", null, null),
        SupportsNewSeason: true);

    public EventInfo[] ProjectInfo(EventConfiguration configuration) => [Definition.DetailedInfo(configuration, "")];

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(
        EventConfiguration configuration, bool prepareState, CancellationToken ct) =>
        new(await rules.HasUsableFriendshipCoinAsync(ct).ConfigureAwait(false)
            ? null : "当前内容档案缺少可用的友情深渊硬币。");
}
