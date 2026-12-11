using System.Collections.Immutable;
using Dfo.Server.Abstractions.Benefits;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Benefits;

namespace Dfo.Server.Application.GameplayParameters;

internal readonly record struct GlobalDropBenefitContext;

internal sealed class DropDrawMultiplierDomainService(
    GameplayBenefitsQuery<GlobalDropBenefitContext> benefits, GameplayParameterRuleService rules)
    : IDropDrawMultiplierDomainService
{
    public async ValueTask<DropDrawMultipliers> CurrentAsync(CancellationToken ct)
    {
        var declared = await benefits.ReadAsync(new(), ct, GameplayBenefitScope.Global).ConfigureAwait(false);
        return rules.ComposeDropMultipliers(declared.Effects<DropDrawMultiplierBenefit>().ToImmutableArray());
    }
}
