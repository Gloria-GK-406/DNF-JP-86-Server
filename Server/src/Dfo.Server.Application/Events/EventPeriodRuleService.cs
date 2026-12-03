using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class EventPeriodRuleService : IEventPeriodRuleService
{
    public bool IsActive(EventConfiguration? configuration, DateTimeOffset at) =>
        Status(configuration, at) == EventPeriodStatus.Active;

    public EventPeriodStatus Status(EventConfiguration? configuration, DateTimeOffset at)
    {
        if (configuration is not { Enabled: true, StartsAt: { } start, EndsAt: { } end })
            return EventPeriodStatus.Disabled;
        if (at < start) return EventPeriodStatus.Scheduled;
        return at < end ? EventPeriodStatus.Active : EventPeriodStatus.Expired;
    }
}
