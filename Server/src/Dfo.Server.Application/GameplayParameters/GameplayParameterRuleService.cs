using System.Collections.Immutable;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Characters;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.GameplayParameters;

/// <summary>Interprets parameter sources inside the neutral query component.</summary>
internal sealed class GameplayParameterRuleService(IEventPeriodRuleService periods)
{
    public int FatigueSourceId => UnlimitedFatigueEvent.Definition.EventId;
    public int DropSourceId => DropRateEvent.Definition.EventId;

    public bool ShouldConsume(EventConfiguration? configuration, DateTimeOffset at) =>
        !periods.IsActive(configuration, at);

    public DropDrawMultipliers ComposeDropMultipliers(ImmutableArray<DropDrawMultiplierBenefit> effects) =>
        effects.Length switch
        {
            0 => DropDrawMultipliers.Default,
            1 => effects[0].Multipliers,
            _ => new(DropDrawEntries.All.ToDictionary(entry => entry,
                entry => effects.Aggregate(DropDrawMultipliers.Minimum, (result, effect) =>
                    Math.Min(DropDrawMultipliers.Maximum, result * effect.Multipliers.For(entry))))),
        };

    public DropDrawMultipliers Multipliers(EventConfiguration? configuration, DateTimeOffset at) =>
        periods.IsActive(configuration, at)
            ? DropDrawMultiplierParameters.Read(configuration!.Parameters)
            : DropDrawMultipliers.Default;
}
