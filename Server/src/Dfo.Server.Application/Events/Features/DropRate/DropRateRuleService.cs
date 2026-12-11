using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

/// <summary>Reads the drop-rate event's configuration as the multipliers in force at a moment.</summary>
internal sealed class DropRateRuleService(IEventPeriodRuleService periods)
{
    public DropDrawMultipliers Multipliers(EventConfiguration? configuration, DateTimeOffset at) =>
        periods.IsActive(configuration, at)
            ? DropDrawMultiplierParameters.Read(configuration!.Parameters)
            : DropDrawMultipliers.Default;
}
