using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

public sealed class SeriaDecorationEvent(SeriaDecorationRuleService rules,
    ISeriaDecorationPersistence progress) : IManagedEventDeclaration, IManagedEventActivationCheck, IManagedEventInfoContribution,
    IManagedEventConfigurationConstraint, IManagedEventSeasonReset
{
    public const int EventId = 3519;
    public static ManagedEventDefinition Definition { get; } = new(EventId, "seria-decoration",
        new(0, "initial", false, "赛丽亚房间装饰", "房间装饰", "活动期间每天登录收取一件材料，装饰九次后可收到两顶蛋糕帽。", "", "", null, null),
        SupportsNewSeason: true)
    {
        DefaultNewSeasonDurationDays = 21,
    };

    public EventInfo[] ProjectInfo(EventConfiguration configuration) => [Definition.DetailedInfo(configuration, "")];

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct)
    {
        var problem = await rules.CheckAvailabilityAsync(configuration.EndsAt, prepareState, ct).ConfigureAwait(false);
        if (problem is not null || !prepareState) return new(problem);
        // The framework uses non-null state to tell a previously activated period from a first-use schedule.
        return new(null, JsonSerializer.SerializeToElement(true));
    }

    public async ValueTask ValidatePeriodChangeAsync(EventConfiguration current, DateTimeOffset startsAt,
        DateTimeOffset endsAt, CancellationToken ct)
    {
        if ((current.StartsAt != startsAt || current.EndsAt != endsAt)
            && await progress.HasProgressAsync(current.SeasonId, ct).ConfigureAwait(false))
            throw new ArgumentException("已发放的装饰材料具有本期时限，请新建期次以调整活动日期。");
    }

    public ValueTask ResetSeasonAsync(CancellationToken ct) => progress.ClearAsync(ct);
}
