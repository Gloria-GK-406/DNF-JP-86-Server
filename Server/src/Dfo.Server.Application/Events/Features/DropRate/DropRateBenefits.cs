using Dfo.Server.Abstractions.Benefits;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Benefits;
using Dfo.Server.Application.GameplayParameters;

namespace Dfo.Server.Application.Events;

/// <summary>While the event runs, every global drop draw uses the multipliers it is configured with.</summary>
internal sealed class DropRateBenefits(IEventPersistence sources, IEventPeriodRuleService periods)
    : IGameplayBenefitSource<GlobalDropBenefitContext>
{
    public async ValueTask<GameplayBenefitBatch> DescribeAsync(
        GlobalDropBenefitContext context, DateTimeOffset at, CancellationToken ct)
    {
        var configuration = await sources.ConfigurationAsync(DropRateEvent.Definition.EventId, ct).ConfigureAwait(false);
        var multipliers = periods.IsActive(configuration, at)
            ? DropDrawMultiplierParameters.Read(configuration!.Parameters)
            : DropDrawMultipliers.Default;
        return new("drop-rate-event", GameplayBenefitScope.Global,
            ReferenceEquals(multipliers, DropDrawMultipliers.Default) ? []
                : [new("draw-multipliers", "drop rate event", 0, new DropDrawMultiplierBenefit(multipliers),
                    configuration?.StartsAt, configuration?.EndsAt)]);
    }
}
