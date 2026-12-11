using Dfo.Server.Data.Accounts;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class PcRoomTimePointEvent(PcRoomTimePointRuleService rules, IPcRoomTimePointPersistence progress,
    IPcRoomTimePointEligibility eligibility)
    : IManagedEventDeclaration, IManagedEventActivationCheck, IManagedEventConfigurationConstraint, IManagedEventDynamicSurface
{
    public static ManagedEventDefinition Definition { get; } = new(228, "pcroom-time-point",
        new(0, "initial", false, "累积在线得好礼", "累积在线",
            "同账号每天在游戏内累计在线 30、60、120、180 分钟，可在左上角活动窗口分别领取奖励。当天达到第 4 阶段记 1 次，累计 5、10、15、20 次可领额外奖励。奖励发至邮箱。",
            "", "", null, null), true)
    {
        Calendar = [new()],
    };

    public bool ShowsCalendarTo(AccountId account) => eligibility.IsEligible(account);

    // Play follows the rules frozen at enable; a period whose frozen rules no longer read shows nothing.
    public EventInfo[] ProjectCalendar(EventConfiguration configuration, EventInfo[] declared) =>
        configuration.State is { } frozen && rules.Effective(frozen) is not null ? declared : [];

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct) => rules.CheckAvailabilityAsync(configuration, prepareState, ct);

    public async ValueTask ValidatePeriodChangeAsync(EventConfiguration current, DateTimeOffset startsAt, DateTimeOffset endsAt,
        CancellationToken ct)
    {
        if ((current.StartsAt != startsAt || current.EndsAt != endsAt) && await progress.HasProgressAsync(current.SeasonId, ct))
            throw new ArgumentException("本期已有玩家进度。改期请新建期次。");
    }
}
