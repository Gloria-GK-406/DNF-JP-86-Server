using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

public sealed class WeeklyAttendanceEvent(IWeeklyAttendancePersistence store, IWeeklyAttendanceRuleService rules)
    : IManagedEventDeclaration, IManagedEventInfoContribution, IManagedEventActivationCheck,
      IManagedEventConfigurationConstraint
{
    public const string ClaimRefreshKind = "claim";

    public static ManagedEventDefinition Definition { get; } = new(2208, "weekly-attendance",
        new(0, "initial", false, "累计周签到", "周签到", "", "", "", null, null), SupportsNewSeason: true);

    public EventInfo[] ProjectInfo(EventConfiguration c) => [Definition.DetailedInfo(c, "total attendance check event/0/0")];

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration c, bool prepareState, CancellationToken ct)
    {
        var (definition, error) = await rules.DefinitionAsync(c.State, ct);
        return definition is null ? new(error ?? "签到规则不可用。")
            : new(null, prepareState ? JsonSerializer.SerializeToElement(definition) : null);
    }

    public async ValueTask ValidatePeriodChangeAsync(EventConfiguration current, DateTimeOffset startsAt, DateTimeOffset endsAt,
        CancellationToken ct)
    {
        if ((current.StartsAt != startsAt || current.EndsAt != endsAt)
            && await store.HasProgressAsync(Definition.EventId, current.SeasonId, ct))
            throw new ArgumentException("已有玩家进度的期次不能改变时间范围，请显式创建新期次。");
    }
}
