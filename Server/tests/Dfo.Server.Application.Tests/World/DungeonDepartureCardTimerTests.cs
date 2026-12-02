using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.CardReward;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;
using static Dfo.Server.Application.Tests.World.DungeonDepartureProtocolCharacterizationTests;

namespace Dfo.Server.Application.Tests.World;

[Trait("Category", "Unit")]
public sealed class DungeonDepartureCardTimerTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Failed_dungeon_departure_does_not_commit_the_pending_automatic_card_reward(bool giveUp)
    {
        var delay = new CardDelay();
        var flipStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var failure = new IOException("Injected in the departure write unit.");
        var calls = 0;
        using var run = await TwoMemberRun.EnterAsync(services: services =>
        {
            services.AddSingleton<IDungeonCardPresentationDelay>(delay);
            Decorate<IDungeonExitDomainService>(services, exits => ProtocolAlgorithmFixture.Decorate(exits, (method, _) =>
            {
                if (!giveUp && method.Name == nameof(IDungeonExitDomainService.EndWholeRunAsync))
                {
                    calls++;
                    return (true, ValueTask.FromException<IReadOnlyList<CharacterId>>(failure));
                }
                if (giveUp && method.Name == nameof(IDungeonExitDomainService.GiveUpAsync))
                {
                    calls++;
                    return (true, ValueTask.FromException<DungeonGiveUpResult>(failure));
                }
                return (false, null);
            }));
            Decorate<ICardFlipDomainService>(services, flips => ProtocolAlgorithmFixture.Decorate(flips, (method, _) =>
            {
                if (method.Name == nameof(ICardFlipDomainService.FlipAsync))
                    flipStarted.TrySetResult();
                return (false, null);
            }));
        });
        var receiver = giveUp ? run.Leader : run.Member;
        var services = run.F.Services;
        var runs = services.DungeonRuns();
        TestGameplay.Run(services, () =>
        {
            var member = receiver.CharacterId;
            Assert.NotNull(runs.TryOpenClear(member, run.RunId, runs.Find(member)!.RoomVersion));
            Assert.NotNull(runs.FixClearRewardCards(member, run.RunId,
                new(ClearRewardCardKind.Free, [new(0, null)], 7),
                new(ClearRewardCardKind.Paid, [new(0, null)], 0), 0));
            Assert.NotNull(runs.CommitSettlement(Assert.IsType<DungeonSettlementClaim>(runs.TryClaimSettlement(member, run.RunId))));
            Assert.NotNull(runs.TryOpenCardLayout(member, run.RunId));
            services.GetRequiredService<IDungeonCardPresentationControl>().ScheduleAutoFlip(receiver, run.RunId);
        });

        using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var timer = await delay.Entered.Task.WaitAsync(budget.Token);
        long Gold() => run.F.Scalar($"SELECT carried_gold FROM character_stats WHERE character_id={receiver.CharacterId.Value}");
        var before = Gold();
        var error = await Record.ExceptionAsync(() =>
            run.WireAsync(Side.Leader, giveUp ? (ushort)0x2A : (ushort)0x48, giveUp ? [] : [1, 2]).AsTask());
        Assert.NotNull(error);
        Assert.True(DungeonExitLifecycleTests.Contains(error, failure));
        Assert.Equal(1, calls);
        Assert.Equal(run.RunId, runs.Find(receiver.CharacterId)?.RunId);
        Assert.True(services.GetRequiredService<ISelectedSessionDomainService>().IsInWorld(receiver));

        delay.Due.TrySetResult();
        if (!timer.IsCancellationRequested)
            await flipStarted.Task.WaitAsync(budget.Token);
        TestGameplay.Run(services, () =>
        {
            Assert.Equal(before, Gold());
            Assert.False(runs.Find(receiver.CharacterId)!.ClearRewardCards!.IsClaimed(ClearRewardCardKind.Free, 0));
        });
    }

    private static void Decorate<T>(IServiceCollection services, Func<T, T> decorate) where T : class
    {
        var original = services.Last(value => value.ServiceType == typeof(T));
        services.AddSingleton<T>(provider => decorate((T)(
            original.ImplementationFactory?.Invoke(provider)
            ?? original.ImplementationInstance
            ?? ActivatorUtilities.GetServiceOrCreateInstance(provider, original.ImplementationType!))));
    }

    private sealed class CardDelay : IDungeonCardPresentationDelay
    {
        public TaskCompletionSource<CancellationToken> Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Due { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async ValueTask WaitAsync(TimeSpan delay, CancellationToken cancellationToken)
        {
            Entered.TrySetResult(cancellationToken);
            await Due.Task.WaitAsync(cancellationToken);
        }
    }
}
