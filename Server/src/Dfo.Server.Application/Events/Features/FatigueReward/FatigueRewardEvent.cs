using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

public sealed class FatigueRewardEvent(FatigueRewardRuleService rules)
    : IManagedEventDeclaration, IManagedEventActivationCheck, IManagedEventDynamicSurface
{
    // A21 maps this EVENT_INFO identity to HUD button 0x42. The managed entry remains separate.
    private const int NativeHudEventId = 156;
    private const string NativeCalendarLink = "fatigue use reward window/0/0";

    private static readonly string PlayGuide = "点击底部疲劳活动图标或活动日历中的本活动可打开领奖窗口。"
        + $"账号每日实际消耗 {FatigueRewardRuleService.RequiredFatigue} 点疲劳后可领取，奖励寄给当前角色。";

    public static ManagedEventDefinition Definition { get; } = new(30523, "fatigue-reward",
        new(0, "initial", false, "消耗疲劳累计领奖", "疲劳奖励", "", "", "", null, null), SupportsNewSeason: true)
    {
        Calendar = [new() { LinkKey = NativeCalendarLink }, ManagedEventCalendarRow.Marker(NativeHudEventId)],
    };

    public EventInfo[] ProjectCalendar(EventConfiguration configuration, EventInfo[] declared)
    {
        var details = string.IsNullOrEmpty(configuration.Description) ? PlayGuide : $"{PlayGuide}\n{configuration.Description}";
        return [declared[0] with { Description = details }, declared[1]];
    }

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct) =>
        new(await rules.CheckAvailabilityAsync(ct).ConfigureAwait(false));
}
