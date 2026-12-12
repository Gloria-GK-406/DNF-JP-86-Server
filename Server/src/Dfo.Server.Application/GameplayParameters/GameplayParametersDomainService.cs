using Dfo.Server.Abstractions.Characters;

namespace Dfo.Server.Application.GameplayParameters;

/// <summary>Read-through gameplay parameters. No derived state is stored or reconciled.</summary>
internal sealed class GameplayParametersDomainService(IEnumerable<IFatigueConsumptionWaiver> waivers, TimeProvider clock)
    : IFatigueConsumptionQuery
{
    public async ValueTask<bool> ShouldConsumeAsync(CancellationToken cancellationToken)
    {
        var at = clock.GetUtcNow();
        foreach (var waiver in waivers)
            if (await waiver.WaivesAsync(at, cancellationToken).ConfigureAwait(false))
                return false;
        return true;
    }
}
