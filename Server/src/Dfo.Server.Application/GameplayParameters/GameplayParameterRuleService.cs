using System.Collections.Immutable;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.GameplayParameters;

/// <summary>Combines the drop multipliers every global benefit source declares.</summary>
internal sealed class GameplayParameterRuleService
{
    public DropDrawMultipliers ComposeDropMultipliers(ImmutableArray<DropDrawMultiplierBenefit> effects) =>
        effects.Length switch
        {
            0 => DropDrawMultipliers.Default,
            1 => effects[0].Multipliers,
            _ => new(DropDrawEntries.All.ToDictionary(entry => entry,
                entry => effects.Aggregate(DropDrawMultipliers.Minimum, (result, effect) =>
                    Math.Min(DropDrawMultipliers.Maximum, result * effect.Multipliers.For(entry))))),
        };
}
