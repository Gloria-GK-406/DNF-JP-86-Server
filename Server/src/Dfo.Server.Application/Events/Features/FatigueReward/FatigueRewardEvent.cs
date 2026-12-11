using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

public sealed class FatigueRewardEvent(FatigueRewardRuleService rules)
    : IManagedEventDeclaration, IManagedEventParameters, IManagedEventActivationCheck, IManagedEventDynamicSurface
{
    // A21 maps this EVENT_INFO identity to HUD button 0x42. The managed entry remains separate.
    private const int NativeHudEventId = 156;
    private const string NativeCalendarLink = "fatigue use reward window/0/0";

    public static ManagedEventDefinition Definition { get; } = new(30523, "fatigue-reward",
        new(0, "initial", false, "消耗疲劳累计领奖", "疲劳奖励", "", "", "", null, null)
        {
            Parameters = JsonSerializer.SerializeToElement(FatigueRewardParameters.Default),
        }, SupportsNewSeason: true)
    {
        Calendar = [new() { LinkKey = NativeCalendarLink }, ManagedEventCalendarRow.Marker(NativeHudEventId)],
    };

    public EventInfo[] ProjectCalendar(EventConfiguration configuration, EventInfo[] declared)
    {
        var rule = rules.Read(configuration);
        var play = $"账号每日实际消耗 {rule.RequiredFatigue} 点疲劳后，可在城镇普通聊天输入 !fatigue claim，奖励寄给当前角色。输入 !fatigue 查询进度。";
        if (rule.MatchesNativeContent)
            play = $"点击底部疲劳活动图标或活动日历中的本活动可打开领奖窗口。{play}";
        var details = string.IsNullOrEmpty(configuration.Description) ? play : $"{play}\n{configuration.Description}";
        // Without the native window the calendar row has nothing to open.
        var calendar = declared[0] with { Description = details, LinkKey = rule.MatchesNativeContent ? declared[0].LinkKey : "" };
        return rule.MatchesNativeContent ? [calendar, declared[1]] : [calendar];
    }

    public JsonElement ConfigureParameters(JsonElement? submitted) =>
        rules.Configure(submitted);

    public JsonElement? DescribeParameters(EventConfiguration configuration) => configuration.Parameters;

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct) =>
        new((await rules.ReadAvailableAsync(configuration, ct).ConfigureAwait(false)).UnavailableReason);
}
