using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Application.Execution.Outbox;
using Dfo.Server.Application.Sessions.Lifecycle;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Dfo.Server.Application.Execution;

/// <summary>RQ-002: every key selects the one executor until sharding is designed.</summary>
public sealed class GameplayShardSelector(GameplayExecutor executor)
{
    public GameplayExecutor Select(GameplayShardKey key) => executor;
}

public sealed class GameplayQueue(GameplayShardSelector selector) : IGameplayQueue
{
    public ValueTask<T> RunAsync<T>(GameplayWork<T> work, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(work);
        return selector.Select(work.Key).RunAsync(work, cancellationToken);
    }

    public ValueTask RunAsync(GameplayWork work, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(work);
        return selector.Select(work.Key).RunAsync(work, cancellationToken);
    }
}

public static class GameplayExecutionServiceCollectionExtensions
{
    /// <summary>
    /// Called by <c>AddCommandDispatching</c>, so every container with a command bus or dispatcher has
    /// the one executor; it stops when the container is disposed.
    /// </summary>
    public static IServiceCollection AddGameplayExecution(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        // A container built from AddCommandDispatching alone may have no logging; the executor needs it.
        services.AddLogging();
        services.TryAddSingleton<GameplayExecutor>();
        services.TryAddSingleton<GameplayShardSelector>();
        services.TryAddSingleton<IGameplayQueue, GameplayQueue>();
        // Every send, close and immediate projection of a job is registered in its outbox and handed
        // to the outbound sender when the job ends (RQ-030); the transport registers none of them.
        // A close a CMD's outbox carries is the cause of that connection's teardown (RQ-050).
        services.TryAddSingleton<GameplayCloseCauses>();
        services.TryAddSingleton<GameplayDepthGuard>();
        services.TryAddSingleton<SelectedSessionBindings>();
        services.TryAddSingleton<GhostSessionMailbox>();
        services.TryAddSingleton(provider =>
        {
            var causes = provider.GetRequiredService<GameplayCloseCauses>();
            var logger = provider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<GameplayOutbox>>();
            return new GameplayOutboxes(provider.GetService<IOutboundSender>(), causes, logger,
                provider.GetRequiredService<SelectedSessionBindings>(), provider.GetRequiredService<GhostSessionMailbox>());
        });
        services.TryAddSingleton<OutboxNetworkMessageSender>();
        services.TryAddSingleton<INetworkMessageSender>(provider => provider.GetRequiredService<OutboxNetworkMessageSender>());
        services.TryAddSingleton<ICommandMessageOutbox>(provider => provider.GetRequiredService<OutboxNetworkMessageSender>());
        services.TryAddSingleton<OutboxConnectionCloser>();
        services.TryAddSingleton<INetworkConnectionCloser>(provider => provider.GetRequiredService<OutboxConnectionCloser>());
        services.TryAddSingleton<ICommandConnectionClosures>(provider => provider.GetRequiredService<OutboxConnectionCloser>());
        services.TryAddSingleton<IOutboundOrdering, GameplayOutboxOrdering>();
        // A host stops the executor after its services and producers (RQ-009); a bare container
        // still stops it on disposal.
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, GameplayExecutorLifetime>());
        return services;
    }
}
