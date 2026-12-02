using System.Collections.Immutable;
using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Application.Activities;
using Dfo.Server.Application.Tests.Sessions.Lifecycle;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Application.World.IllusionTower;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.World;

public sealed partial class IllusionTowerDomainServiceTests
{
    [Fact]
    public async Task A_rolled_back_tower_departure_is_cleaned_by_the_next_ghost_delivery_attempt()
    {
        using var fixture = Fixture(rewards: true, configure: services =>
        {
            GhostSessionTestFlow.UseLiveBindings(services);
            services.AddSingleton<IllusionTowerRewardDomainService>();
            services.AddSingleton<IIllusionTowerRewardDomainService, RollbackOnceAfterRewards>();
        });
        var services = fixture.Services;
        var tower = Tower(fixture);
        var leaver = fixture.Session;
        var peer = await TestGameplay.RunAsync(services, async () =>
        {
            await fixture.Seed(65, 4183, 3);
            var member = await TowerSourceMembers.AddAsync(fixture, 3, 2, 50, 4183);
            var run = (await tower.EnterAsync([new(leaver, 0), new(member, 1)], leaver, 42, default, 11001)).Run!;
            var leader = Context(run, leaver);
            var memberContext = Context(run, member);
            await tower.LoadAsync(leader, default);
            await tower.LoadAsync(memberContext, default);
            await tower.StartAsync(leader, default);
            var death = await TestEffectFootprints.Run([leaver, member],
                footprint => tower.DieAsync(memberContext, footprint, default));
            Assert.True(death.Changed);
            return member;
        });

        var lifecycle = services.GetRequiredService<INetworkConnectionLifecycleDispatcher>();
        var failure = await Record.ExceptionAsync(() => lifecycle.DispatchDisconnectedAsync(fixture.Connection, default).AsTask());
        Assert.NotNull(failure);
        Assert.Null(TransactionOutcomeUncertainException.Find(failure));
        var rewards = Assert.IsType<RollbackOnceAfterRewards>(services.GetRequiredService<IIllusionTowerRewardDomainService>());
        Assert.Equal(DomainTransactionCompletion.ConfirmedRollback, rewards.First!.Completion);
        Assert.Equal(1, rewards.Settlements);
        Assert.NotNull(tower.Find(leaver));
        Assert.Null(tower.Find(peer)!.Completion);
        Assert.Null(services.GetRequiredService<ISelectedSessionDomainService>().StandingOf(leaver));
        var activities = services.GetRequiredService<CharacterActivityStore>();
        Assert.Equal(CharacterActivity.None, activities.Read(leaver, CharacterActivity.IllusionTowerSeat));

        await GhostSessionTestFlow.RegisterAndSweepAsync(services, fixture.Connection, leaver);
        Assert.Equal(2, rewards.Settlements);
        Assert.Null(tower.Find(leaver));
        Assert.True(tower.Find(peer)?.Completion?.Settled);
        Assert.Equal(CharacterActivity.None, activities.Read(leaver, CharacterActivity.IllusionTowerSeat));
    }

    private sealed class RollbackOnceAfterRewards(IllusionTowerRewardDomainService rewards, IDomainTransactionAccessor transactions)
        : IIllusionTowerRewardDomainService
    {
        public DomainTransaction? First { get; private set; }
        public int Settlements { get; private set; }

        public ValueTask<ImmutableArray<TowerKillReward>> KillAsync(IllusionTowerSnapshot run, TowerActor actor,
            IEffectFootprintRecorder footprint, CancellationToken cancellationToken) =>
            rewards.KillAsync(run, actor, footprint, cancellationToken);

        public async ValueTask<TowerSettlementReceipt> SettleAsync(IllusionTowerSnapshot run, ulong seed,
            IEffectFootprintRecorder footprint, CancellationToken cancellationToken)
        {
            var receipt = await rewards.SettleAsync(run, seed, footprint, cancellationToken);
            if (++Settlements == 1)
            {
                First = (DomainTransaction)transactions.Current!;
                throw new IOException("Injected before tower settlement commit.");
            }
            return receipt;
        }
    }
}
