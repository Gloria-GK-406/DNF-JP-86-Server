using Dfo.Server.Data.Events;

namespace Dfo.Server.Abstractions.Events;

public interface IEventPeriodRuleService
{
    bool IsActive(EventConfiguration? configuration, DateTimeOffset at);
    EventPeriodStatus Status(EventConfiguration? configuration, DateTimeOffset at);
}

public enum EventPeriodStatus
{
    Disabled,
    Scheduled,
    Active,
    Expired,
}
