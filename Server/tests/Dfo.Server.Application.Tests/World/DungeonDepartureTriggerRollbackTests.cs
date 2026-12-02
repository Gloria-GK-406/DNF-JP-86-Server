using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.CharacterDeath;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;
using static Dfo.Server.Application.Tests.World.DungeonDepartureProtocolCharacterizationTests;

namespace Dfo.Server.Application.Tests.World;

/// <summary>
/// A departure path hands its departure to <see cref="IDungeonDepartureTrigger"/> only after its domain unit
/// returned: when the unit throws (and rolls back), no post-write finish runs. Pinned for L1 (EPLP leave, whole-run end) and
/// L4 (ordinary return timer) through the production container, with the trigger replaced by a recorder. Each
/// path also has a control in which the unit succeeds, so an unwired recorder cannot pass the rollback test.
/// </summary>
[Trait("Category", "Unit")]
public sealed class DungeonDepartureTriggerRollbackTests
{
    private const ushort Eplp = 0x48;

    [Fact]
    public async Task L1_eplp_leave_whose_whole_run_end_throws_triggers_no_departure()
    {
        var departures = new RecordingTrigger();
        var ends = 0;
        using var run = await TwoMemberRun.EnterAsync(services: services =>
        {
            services.AddSingleton<IDungeonDepartureTrigger>(departures);
            Replace<IDungeonExitDomainService>(services, exits => ProtocolAlgorithmFixture.Decorate(exits, (method, _) =>
                method.Name == nameof(IDungeonExitDomainService.EndWholeRunAsync)
                    ? (true, Fail<IReadOnlyList<CharacterId>>(ref ends))
                    : (false, null)));
        });

        _ = await Record.ExceptionAsync(() => run.WireAsync(Side.Leader, Eplp, [1, 2]).AsTask());

        Assert.Equal(1, ends);
        Assert.Empty(departures.Calls);
        Assert.Equal([run.Leader, run.Member], run.Deliveries.Find(run.RunId));
    }

    [Fact]
    public async Task L1_eplp_leave_whose_whole_run_end_returns_triggers_one_party_return_departure()
    {
        var departures = new RecordingTrigger();
        using var run = await TwoMemberRun.EnterAsync(services: services =>
            services.AddSingleton<IDungeonDepartureTrigger>(departures));

        await run.WireAsync(Side.Leader, Eplp, [1, 2]);

        var departure = Assert.Single(departures.Calls);
        Assert.Equal((run.RunId, DungeonDepartureReason.PartyReturn), (departure.Run, departure.Reason));
        Assert.Equal(run.RunId, departure.Snapshot?.RunId);
        Assert.Equal(
            [new(run.Leader.CharacterId, run.Leader, true), new DungeonDepartingMember(run.Member.CharacterId, run.Member, true)],
            departure.Members);
    }

    [Fact]
    public async Task L4_return_whose_run_end_throws_triggers_no_departure()
    {
        var departures = new RecordingTrigger();
        var ends = 0;
        using var run = await TwoMemberRun.EnterAsync(services: services =>
        {
            services.AddSingleton<IDungeonDepartureTrigger>(departures);
            Replace<IDungeonRunTimerDomainService>(services, timers => ProtocolAlgorithmFixture.Decorate(timers, (method, _) =>
                method.Name == nameof(IDungeonRunTimerDomainService.TryEndPartyWipeAsync)
                    ? (true, Fail<DungeonRunState?>(ref ends))
                    : (false, null)));
        });
        Wipe(run);

        _ = await Record.ExceptionAsync(() => ReturnAsync(run));

        Assert.Equal(1, ends);
        Assert.Empty(departures.Calls);
        Assert.Equal([run.Leader, run.Member], run.Deliveries.Find(run.RunId));
    }

    [Fact]
    public async Task L4_return_whose_run_end_returns_triggers_one_return_timer_departure_for_every_frozen_session()
    {
        var departures = new RecordingTrigger();
        using var run = await TwoMemberRun.EnterAsync(services: services =>
            services.AddSingleton<IDungeonDepartureTrigger>(departures));
        Wipe(run);

        await ReturnAsync(run);

        var departure = Assert.Single(departures.Calls);
        Assert.Equal((run.RunId, DungeonDepartureReason.ReturnTimer), (departure.Run, departure.Reason));
        Assert.Equal(run.RunId, departure.Snapshot?.RunId);
        Assert.Equal(
            [new(run.Leader.CharacterId, run.Leader, true), new DungeonDepartingMember(run.Member.CharacterId, run.Member, true)],
            departure.Members);
    }

    private static ValueTask<T> Fail<T>(ref int calls)
    {
        calls++;
        return ValueTask.FromException<T>(new InvalidOperationException("The departure unit failed."));
    }

    /// <summary>Both members die and the wipe deadline is due now.</summary>
    private static void Wipe(TwoMemberRun run) => TestGameplay.Run(run.F.Services, () =>
    {
        var runs = run.F.Services.DungeonRuns();
        foreach (var session in new[] { run.Leader, run.Member })
            Assert.NotNull(runs.TryMarkParticipantDead(session.CharacterId, run.RunId, runs.Find(run.RunId)!.RoomVersion));
        // The wipe deadline is set ten seconds after the scan that first sees the wipe: scanning ten seconds ago makes it due now.
        _ = runs.FindExpiredPartyWipes(run.F.Clock.GetUtcNow().AddSeconds(-10));
    });

    /// <summary>The timer source's own return of one wiped run.</summary>
    private static Task ReturnAsync(TwoMemberRun run) =>
        run.F.Services.GetRequiredService<DungeonPartyWipeService>().ReturnAsync(run.RunId, default, false).AsTask();

    private static void Replace<T>(IServiceCollection services, Func<T, T> decorate) where T : class
    {
        var original = services.Last(value => value.ServiceType == typeof(T));
        services.AddSingleton<T>(provider => decorate((T)(
            original.ImplementationFactory?.Invoke(provider)
            ?? original.ImplementationInstance
            ?? ActivatorUtilities.GetServiceOrCreateInstance(provider, original.ImplementationType!))));
    }

    private sealed class RecordingTrigger : IDungeonDepartureTrigger
    {
        public void BeforeWrite(DungeonDeparture departure) { }

        public List<DungeonDeparture> Calls { get; } = [];

        public ValueTask DepartAsync(DungeonDeparture departure, CancellationToken cancellationToken)
        {
            Calls.Add(departure);
            return ValueTask.CompletedTask;
        }
    }
}
