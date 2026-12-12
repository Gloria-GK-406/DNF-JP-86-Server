using System.Globalization;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class RecommendedClearEvent(IRecommendedClearStore progress, RecommendedClearRuleService rules)
    : IManagedEventDeclaration, IManagedEventActivationCheck, IManagedEventConfigurationConstraint, IManagedEventDynamicSurface
{
    public static ManagedEventDefinition Definition { get; } = new(29530, "recommended-clear",
        new(0, "initial", false, "适正地下城通关活动", "适正通关", "", "", "", null, null), SupportsNewSeason: true)
    {
        Calendar = [new()],
    };

    public EventInfo[] ProjectCalendar(EventConfiguration configuration, EventInfo[] declared)
    {
        var activeRules = rules.Read(configuration);
        var tiers = string.Join("、", activeRules.Tiers.Select(tier => tier.Clears.ToString(CultureInfo.InvariantCulture)));
        var instructions = $"等级 {activeRules.MinimumLevel} 起，每游戏日通关适正普通地下城 {tiers} 次达标。奖励通过角色邮箱领取。";
        return [declared[0] with
        {
            Description = string.IsNullOrEmpty(configuration.Description)
                ? instructions : instructions + "\n" + configuration.Description,
        }];
    }

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration, bool prepareState, CancellationToken ct) =>
        rules.VerifyAsync(configuration, prepareState, ct);

    public async ValueTask ValidatePeriodChangeAsync(EventConfiguration current, DateTimeOffset startsAt,
        DateTimeOffset endsAt, CancellationToken ct)
    {
        if ((current.StartsAt != startsAt || current.EndsAt != endsAt)
            && await progress.HasProgressAsync(current.SeasonId, ct).ConfigureAwait(false))
            throw new ArgumentException("已产生适正通关进度的期次不能改期，请创建新期次。");
    }
}
