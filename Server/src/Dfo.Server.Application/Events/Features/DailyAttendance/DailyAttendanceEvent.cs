using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.DomainEvents;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

public sealed class DailyAttendanceEvent(IDailyAttendancePersistence progress, DailyAttendanceRuleService rules)
    : IManagedEventDeclaration, IManagedEventInfoContribution, IManagedEventActivationCheck, IManagedEventConfigurationConstraint
{
    public const string ClaimRefreshKind = "claim";

    public static ManagedEventDefinition Definition { get; } = new(2370, "daily-attendance",
        new(0, "initial", false, "每日签到得好礼", "每日签到",
            "Lv17 起，同账号每天通关 2 次推荐地下城即完成签到，日奖发至邮箱。累计签到满 5、15、20 天，可在活动窗口领取额外奖励。",
            "", "", null, null), SupportsNewSeason: true);

    public EventInfo[] ProjectInfo(EventConfiguration configuration) =>
        [Definition.DetailedInfo(configuration, "") with { ClientSettings = [rules.ClientClearTarget] }];

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration, bool prepareState,
        CancellationToken ct)
    {
        var (_, snapshot, error) = await rules.ReadAsync(configuration.State, ct);
        return new(error, prepareState ? snapshot : null);
    }

    public async ValueTask ValidatePeriodChangeAsync(EventConfiguration current, DateTimeOffset startsAt, DateTimeOffset endsAt,
        CancellationToken ct)
    {
        if ((current.StartsAt != startsAt || current.EndsAt != endsAt)
            && await progress.HasProgressAsync(Definition.EventId, current.SeasonId, ct))
            throw new ArgumentException("已有签到进度的期次不能改期，请创建新期次。");
    }
}

internal static class DailyAttendanceRegistration
{
    internal static void AddDailyAttendance(this IServiceCollection services)
    {
        services.AddManagedEvent<DailyAttendanceEvent>();
        services.TryAddSingleton<DailyAttendanceRuleService>();
        services.TryAddSingleton<IDailyAttendanceDomainService, DailyAttendanceDomainService>();
        services.AddDomainSubscriber<DungeonClearSettled, DailyAttendanceClearSubscriber>("daily-attendance.dungeon-clear",
            DomainEventDeliveryPolicy.Reliable);
    }
}
