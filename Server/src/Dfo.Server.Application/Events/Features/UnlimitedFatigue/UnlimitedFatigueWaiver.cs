using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;

namespace Dfo.Server.Application.Events;

/// <summary>Fatigue is not consumed while the event's configured period is in force.</summary>
internal sealed class UnlimitedFatigueWaiver(IEventPersistence sources, IEventPeriodRuleService periods) : IFatigueConsumptionWaiver
{
    public async ValueTask<bool> WaivesAsync(DateTimeOffset at, CancellationToken ct) =>
        periods.IsActive(await sources.ConfigurationAsync(UnlimitedFatigueEvent.Definition.EventId, ct).ConfigureAwait(false), at);
}
