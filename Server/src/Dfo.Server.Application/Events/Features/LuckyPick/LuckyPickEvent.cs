using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class LuckyPickEvent(LuckyPickRuleService rules)
    : IManagedEventDeclaration, IManagedEventInfoContribution, IManagedEventActivationCheck
{
    public static ManagedEventDefinition Definition { get; } = new(LuckyPickActivity.EventId, "lucky-pick",
        new(0, "initial", false, "幸运抽签", "幸运抽签", "每天翻开隐藏奖格，奖励送到当前角色的邮箱。",
            "", "", null, null), SupportsNewSeason: true);

    public EventInfo[] ProjectInfo(EventConfiguration c) => [Definition.DetailedInfo(c, "")];

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(
        EventConfiguration configuration, bool prepareState, CancellationToken ct) =>
        rules.CheckAvailabilityAsync(configuration, prepareState, ct);
}
