using System.Collections.Frozen;
using Dfo.Server.Abstractions.Inventory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Protocol.Game.UseStackable;

/// <summary>The frames that present one owner's <see cref="ItemUseOutcome"/> after the use reply.</summary>
internal interface IStackableUseOutcomeFrames
{
    Type OutcomeType { get; }

    /// <summary>The frames that follow the reply.</summary>
    /// <param name="standard">
    /// The inventory frames an ordinary use sends after the reply. An owner may keep, extend or replace them:
    /// the client applies the reply's own decrement, so an owner that sends a full receipt drops the absolute slot frame.
    /// </param>
    IEnumerable<IGameServerMessage> Compose(ItemUseOutcome outcome, UseStackableResponse response,
        IReadOnlyList<IGameServerMessage> standard);
}

/// <summary>The outcome-type-keyed table of <see cref="IStackableUseOutcomeFrames"/>.</summary>
internal sealed class StackableUseOutcomes
{
    private readonly FrozenDictionary<Type, IStackableUseOutcomeFrames> frames;

    public StackableUseOutcomes(IEnumerable<IStackableUseOutcomeFrames> registered)
    {
        var table = new Dictionary<Type, IStackableUseOutcomeFrames>();
        foreach (var entry in registered)
            if (!table.TryAdd(entry.OutcomeType, entry))
                throw new InvalidOperationException(
                    $"Item use outcome {entry.OutcomeType.Name} is presented by both {table[entry.OutcomeType].GetType().Name} and {entry.GetType().Name}.");
        frames = table.ToFrozenDictionary();
    }

    public IEnumerable<IGameServerMessage> Compose(ItemUseOutcome? outcome, UseStackableResponse response,
        IReadOnlyList<IGameServerMessage> standard) =>
        outcome is null ? standard
            : frames.TryGetValue(outcome.GetType(), out var owner) ? owner.Compose(outcome, response, standard)
            : throw new InvalidOperationException($"No frames are registered for item use outcome {outcome.GetType().Name}.");
}

internal static class StackableUseOutcomeRegistration
{
    internal static IServiceCollection AddStackableUseOutcomeFrames<TFrames>(this IServiceCollection services)
        where TFrames : class, IStackableUseOutcomeFrames
    {
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IStackableUseOutcomeFrames, TFrames>());
        return services;
    }
}
