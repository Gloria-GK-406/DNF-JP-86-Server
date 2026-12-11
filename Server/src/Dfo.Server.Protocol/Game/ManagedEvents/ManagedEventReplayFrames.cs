using System.Collections.Frozen;
using Dfo.Server.Abstractions.Effects;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Protocol.Game.ManagedEvents;

/// <summary>The frames a managed event's protocol slice projects from its own replay state.</summary>
internal interface IManagedEventReplayStateFrames
{
    Type StateType { get; }

    IEnumerable<IGameServerMessage> Compose(ManagedEventReplayState state);
}

internal abstract class ManagedEventReplayStateFrames<TState> : IManagedEventReplayStateFrames
    where TState : ManagedEventReplayState
{
    public Type StateType => typeof(TState);

    public IEnumerable<IGameServerMessage> Compose(ManagedEventReplayState state) => Compose((TState)state);

    protected abstract IEnumerable<IGameServerMessage> Compose(TState state);
}

/// <summary>The registered replay frames, by managed-event replay state type.</summary>
internal sealed class ManagedEventReplayFrames
{
    private readonly FrozenDictionary<Type, IManagedEventReplayStateFrames> byState;

    public ManagedEventReplayFrames(IEnumerable<IManagedEventReplayStateFrames> frames)
    {
        var registered = new Dictionary<Type, IManagedEventReplayStateFrames>();
        foreach (var frame in frames)
            if (!registered.TryAdd(frame.StateType, frame))
                throw new InvalidOperationException($"{frame.StateType.Name} has more than one replay frame registration.");
        byState = registered.ToFrozenDictionary();
    }

    public static ManagedEventReplayFrames None { get; } = new([]);

    public IEnumerable<IGameServerMessage> Compose(ManagedEventReplayState state) =>
        byState.TryGetValue(state.GetType(), out var frames)
            ? frames.Compose(state)
            : throw new InvalidDataException($"Replay state {state.GetType().Name} has no registered frames.");
}

internal static class ManagedEventReplayFramesRegistration
{
    internal static IServiceCollection AddManagedEventReplayFrames<TFrames>(this IServiceCollection services)
        where TFrames : class, IManagedEventReplayStateFrames
    {
        services.TryAddSingleton<ManagedEventReplayFrames>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IManagedEventReplayStateFrames, TFrames>());
        return services;
    }
}
