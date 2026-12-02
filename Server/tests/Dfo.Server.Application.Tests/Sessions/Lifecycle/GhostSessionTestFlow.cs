using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Execution;
using Dfo.Server.Application.Execution.Outbox;
using Dfo.Server.Application.Sessions.Lifecycle;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Application.Tests.Sessions.Lifecycle;

internal static class GhostSessionTestFlow
{
    internal static void UseLiveBindings(IServiceCollection services) =>
        services.AddSingleton(provider => new GameplayOutboxes(provider.GetRequiredService<IOutboundSender>(),
            provider.GetRequiredService<GameplayCloseCauses>(), provider.GetRequiredService<ILogger<GameplayOutbox>>(),
            provider.GetRequiredService<SelectedSessionBindings>(), provider.GetRequiredService<GhostSessionMailbox>()));

    internal static async Task RegisterAndSweepAsync(IServiceProvider services,
        NetworkConnectionContext connection, SelectedSessionIdentity old)
    {
        var registration = services.GetRequiredService<OutboxNetworkMessageSender>();
        Assert.True(await TestGameplay.RunAsync(services, async () =>
            await registration.RegisterSessionBatchWithOutcomeAsync(connection, old, [new GameServerNoticeMessage("departure fixture")], default)));

        using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var mailbox = services.GetRequiredService<GhostSessionMailbox>();
        Assert.True(await mailbox.WaitAsync(budget.Token));
        var bus = services.GetRequiredService<ICommandBus>();
        Assert.True(await bus.SendInternalAsync(new SweepGhostSessionsCommand(),
            new(GameplayCallSource.Lifecycle, GameplayCallChain.NewRoot(GameplayCallSource.Lifecycle), "test:ghost-sweep")));
        Assert.Empty(TestGameplay.Run(services, mailbox.Take));
    }
}
