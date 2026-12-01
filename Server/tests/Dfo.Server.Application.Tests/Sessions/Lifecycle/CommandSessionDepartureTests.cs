using System.Reflection;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Sessions.Lifecycle;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Application.World.BossTower;
using Dfo.Server.Application.World.IllusionTower;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;
using static Dfo.Server.Application.Tests.Sessions.Lifecycle.SessionDepartureCoordinatorTests;

namespace Dfo.Server.Application.Tests.Sessions.Lifecycle;

/// <summary>The command capability keeps the selected-session lifecycle gate and fixes the footprint at sampling.</summary>
[Trait("Category", "Unit")]
public sealed class CommandSessionDepartureTests
{
    private static readonly SelectedSessionIdentity Peer = Session(2);

    private static CommandExecutionContext Context(bool permitted = true, Func<bool>? authority = null)
    {
        var dispatch = new NetworkDispatchContext(new(Leaver.ConnectionId, NetworkEndpointKind.Game, 10011));
        var request = new CommandRequestContext.ProtocolNonEffect(dispatch,
            new Dfo.Server.Protocol.Game.SelectCharacter.SelectCharacterRequest(GameMessageMetadata.Empty, 0),
            new ProtocolFrameMetadata.Game(GameMessageMetadata.Empty), authority ?? (() => true))
        {
            SelectedSessionCleanup = permitted
                ? CommandSelectedSessionCleanupCapability.SelectedSessionLifecycle
                : CommandSelectedSessionCleanupCapability.None,
        };
        return new(Guid.NewGuid(), typeof(CommandSessionDepartureTests), typeof(CommandSessionDepartureTests)) { Request = request };
    }

    [Fact]
    public async Task A_departure_runs_and_leaves_its_request_finished()
    {
        var world = new Departures();
        var departure = new CommandSessionDeparture(world.Coordinator(Step.In(SessionDepartureSlots.Party, world.Notify("party"))));

        await TestGameplay.RunAsync(async () =>
        {
            var context = Context();
            var result = await departure.DepartAsync(context, Leaver, notifyOwner: true, CancellationToken.None);
            Assert.Equal("party", Assert.IsType<Notice>(Assert.Single(result.Notices)).Name);
            Assert.Null(context.Request!.Failure);
            context.Request.DemandFinished();
        });
    }

    [Fact]
    public async Task The_footprint_owns_exactly_the_sessions_sampled()
    {
        var world = new Departures();
        var foreign = Session(4);
        var owned = new Participant(SessionDepartureSlots.BossTower, capture =>
        {
            capture.Affects(Peer);
            return ValueTask.FromResult<ISessionDepartureAction?>(new Step(context =>
            {
                context.Footprint.DemandActive(Leaver);
                context.Footprint.DemandActive(Peer);
                context.Notify(new Notice("owned"));
                return ValueTask.CompletedTask;
            }));
        });
        var stray = Step.In(SessionDepartureSlots.GeneralRuntime, context =>
        {
            context.Footprint.DemandActive(foreign);
            context.Notify(new Notice("stray"));
            return ValueTask.CompletedTask;
        });
        var departure = new CommandSessionDeparture(world.Coordinator(owned, stray));

        await Assert.ThrowsAsync<InvalidOperationException>(() => TestGameplay.RunAsync(async () =>
        {
            var context = Context();
            await Assert.ThrowsAsync<SessionDepartureFailure>(() =>
                departure.DepartAsync(context, Leaver, notifyOwner: true, CancellationToken.None).AsTask());
            Assert.NotNull(context.Request!.Failure);
        }));

        Assert.Equal("owned", Assert.IsType<Notice>(Assert.Single(world.Delivered!)).Name);
    }

    [Fact]
    public async Task Without_the_lifecycle_permission_nothing_is_sampled()
    {
        var world = new Departures();
        var sampled = 0;
        var departure = new CommandSessionDeparture(world.Coordinator(new Participant(SessionDepartureSlots.Party, _ =>
        {
            sampled++;
            return ValueTask.FromResult<ISessionDepartureAction?>(null);
        })));

        await Assert.ThrowsAsync<InvalidOperationException>(() => TestGameplay.RunAsync(async () =>
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                departure.DepartAsync(Context(permitted: false), Leaver, notifyOwner: true, CancellationToken.None).AsTask())));

        Assert.Equal(0, sampled);
        Assert.Empty(world.Log);
    }

    // ---- the request gate (carried over from the exact cleanup's command capability) -------------------------------

    private static ICommandWorkUnits Units(DomainTransactionScope? scope = null) => new CommandWorkUnits(
        scope ?? TestRequired.TransactionScope(), TestSessionSafety.Create(new ServiceCollection().BuildServiceProvider()));

    /// <summary>A request already failed may still run its fixed departure, whose steps commit on their own; nothing else.</summary>
    [Fact]
    public async Task Sticky_failure_still_allows_only_the_fixed_departure_and_its_independent_commit()
    {
        var world = new Departures();
        var departure = new CommandSessionDeparture(world.Coordinator(Step.In(SessionDepartureSlots.PositionPersistence,
            context =>
            {
                context.Footprint.DemandActive(Leaver);
                return ValueTask.CompletedTask;
            },
            world.Write("position"))));

        await TestGameplay.RunAsync(async () =>
        {
            var context = Context();
            var units = Units();
            var cause = new IOException("ordinary action");
            await Assert.ThrowsAsync<IOException>(() => units.WriteAsync<int>(context, new("failed", []), (_, _) => throw cause).AsTask());

            await departure.DepartAsync(context, Leaver, notifyOwner: true, CancellationToken.None);

            Assert.Equal(["position"], world.Store.Committed);
            Assert.Same(cause, context.Request!.Failure);
            var called = false;
            await Assert.ThrowsAsync<IOException>(() => units.WriteAsync(context, new("forbidden", []), (_, _) =>
            {
                called = true;
                return ValueTask.FromResult(1);
            }).AsTask());
            Assert.False(called);
            Assert.Throws<IOException>(() => context.Request.DemandFinished());
        });
    }

    /// <summary>The owners are what sampling named; whatever a step names afterwards is not one of them.</summary>
    [Fact]
    public async Task Exact_owners_are_frozen_when_sampling_ends()
    {
        var world = new Departures();
        var third = Session(3);
        var foreign = Session(4);
        SessionDepartureCapture? held = null;
        var departure = new CommandSessionDeparture(world.Coordinator(new Participant(SessionDepartureSlots.BossTower, capture =>
        {
            held = capture;
            capture.Affects(Peer);
            capture.Affects(third);
            return ValueTask.FromResult<ISessionDepartureAction?>(new Step(async context =>
            {
                await Task.Yield();
                held.Affects(foreign);
                context.Footprint.DemandEffects(new(Peer.AccountId, Peer.CharacterId, Peer));
                context.Footprint.DemandEffects(new(third.AccountId, third.CharacterId, third));
                Assert.Throws<InvalidOperationException>(() => context.Footprint.DemandActive(foreign));
            }));
        })));

        await Assert.ThrowsAsync<InvalidOperationException>(() => TestGameplay.RunAsync(async () =>
        {
            var context = Context();
            await departure.DepartAsync(context, Leaver, notifyOwner: true, CancellationToken.None);
            Assert.NotNull(context.Request!.Failure);
        }));
    }

    /// <summary>Both tower participants name the members their run leaves behind; without a run only the leaver is owned.</summary>
    [Fact]
    public async Task A_departure_reaches_the_members_of_both_tower_runs()
    {
        var third = Session(3);
        var boss = DispatchProxy.Create<IBossTowerDomainService, TowerProxy>();
        ((TowerProxy)(object)boss).Snapshot = new BossTowerSnapshot(Guid.NewGuid(), 11012,
            [new(Leaver, 0, true, false), new(Peer, 1, false, false)], null!, [], null, DateTimeOffset.UtcNow);
        var illusion = DispatchProxy.Create<IIllusionTowerDomainService, TowerProxy>();
        ((TowerProxy)(object)illusion).Snapshot = new IllusionTowerSnapshot(Guid.NewGuid(), 11001,
            [new(Leaver, 0, true, false), new(third, 1, false, false)], null!, [], null, DateTimeOffset.UtcNow);
        var coordinator = new Departures().Coordinator(
            new IllusionTowerDepartureParticipant(illusion, []), new BossTowerDepartureParticipant(boss, []));

        await TestGameplay.RunAsync(async () =>
        {
            Assert.Equal(new HashSet<SelectedSessionIdentity> { Leaver, Peer, third },
                (await coordinator.CaptureAsync(Leaver, notifyOwner: true)).Owners);
            ((TowerProxy)(object)boss).Snapshot = null;
            ((TowerProxy)(object)illusion).Snapshot = null;
            Assert.Equal(new HashSet<SelectedSessionIdentity> { Leaver }, (await coordinator.CaptureAsync(Leaver, notifyOwner: true)).Owners);
        });
    }

    /// <summary>
    /// A departure settles its own steps, so it never runs inside a unit's action: it is refused before anything is
    /// sampled, and the request fails.
    /// </summary>
    [Fact]
    public async Task A_departure_inside_a_units_action_is_refused()
    {
        var world = new Departures();
        var sampled = 0;
        var departure = new CommandSessionDeparture(world.Coordinator(new Participant(SessionDepartureSlots.Party, _ =>
        {
            sampled++;
            return ValueTask.FromResult<ISessionDepartureAction?>(null);
        })));

        await Assert.ThrowsAsync<InvalidOperationException>(() => TestGameplay.RunAsync(async () =>
        {
            var context = Context();
            await Assert.ThrowsAnyAsync<Exception>(() => Units().WriteAsync(context, new("prepare", []), async (_, _) =>
            {
                await departure.DepartAsync(context, Leaver, notifyOwner: true, CancellationToken.None);
                return 1;
            }).AsTask());
            Assert.NotNull(context.Request!.Failure);
        }));

        Assert.Equal(0, sampled);
        Assert.Null(world.Delivered);
    }

    [Fact]
    public async Task Commit_phase_has_no_departure_authority_even_while_the_unit_is_open()
    {
        var world = new Departures();
        var sampled = 0;
        var departure = new CommandSessionDeparture(world.Coordinator(new Participant(SessionDepartureSlots.Party, _ =>
        {
            sampled++;
            return ValueTask.FromResult<ISessionDepartureAction?>(null);
        })));

        await Assert.ThrowsAsync<InvalidOperationException>(() => TestGameplay.RunAsync(async () =>
        {
            var context = Context();
            var scope = TestRequired.TransactionScope();
            await Assert.ThrowsAnyAsync<Exception>(() => Units(scope).WriteAsync(context, new("prepare", []), (_, _) =>
            {
                scope.Current!.Enlist("commit-hook", () => new Marker
                {
                    Commit = async () => await departure.DepartAsync(context, Leaver, notifyOwner: true, CancellationToken.None),
                });
                return ValueTask.FromResult(1);
            }).AsTask());
            Assert.NotNull(context.Request!.Failure);
        }));

        Assert.Equal(0, sampled);
    }

    [Fact]
    public async Task Authority_loss_is_recorded_before_the_departure_and_cannot_return_success()
    {
        var world = new Departures();
        var called = false;
        var departure = new CommandSessionDeparture(world.Coordinator(Step.In(SessionDepartureSlots.Party, context =>
        {
            called = true;
            context.Footprint.DemandActive(Leaver);
            return ValueTask.CompletedTask;
        })));

        await TestGameplay.RunAsync(async () =>
        {
            var context = Context(authority: () => false);
            await departure.DepartAsync(context, Leaver, notifyOwner: true, CancellationToken.None);
            Assert.True(called);
            Assert.NotNull(context.Request!.Failure);
            Assert.Throws<InvalidOperationException>(() => context.Request.DemandFinished());
        });
    }

    [Fact]
    public async Task Closed_wrong_job_and_unpermitted_requests_cannot_invoke_a_departure()
    {
        var world = new Departures();
        var sampled = 0;
        var departure = new CommandSessionDeparture(world.Coordinator(new Participant(SessionDepartureSlots.Party, _ =>
        {
            sampled++;
            return ValueTask.FromResult<ISessionDepartureAction?>(null);
        })));
        CommandExecutionContext? held = null;
        await TestGameplay.RunAsync(() =>
        {
            held = Context();
            return Task.CompletedTask;
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() => TestGameplay.RunAsync(async () =>
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                departure.DepartAsync(held!, Leaver, notifyOwner: true, CancellationToken.None).AsTask());
            var closed = Context();
            closed.Request!.Close();
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                departure.DepartAsync(closed, Leaver, notifyOwner: true, CancellationToken.None).AsTask());
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                departure.DepartAsync(Context(permitted: false), Leaver, notifyOwner: true, CancellationToken.None).AsTask());
        }));

        Assert.Equal(0, sampled);
    }

    [Fact]
    public async Task The_footprint_is_not_reusable_after_the_departure_and_an_overlapping_departure_is_rejected()
    {
        var world = new Departures();
        IEffectFootprintRecorder? held = null;
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var departure = new CommandSessionDeparture(world.Coordinator(Step.In(SessionDepartureSlots.Party, async context =>
        {
            held = context.Footprint;
            await release.Task;
        })));

        await Assert.ThrowsAsync<InvalidOperationException>(() => TestGameplay.RunAsync(async () =>
        {
            var context = Context();
            var first = departure.DepartAsync(context, Leaver, notifyOwner: true, CancellationToken.None).AsTask();
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                departure.DepartAsync(context, Leaver, notifyOwner: true, CancellationToken.None).AsTask());
            release.SetResult();
            await first;
            Assert.Throws<InvalidOperationException>(() => held!.DemandActive(Leaver));
        }));
    }

    public class TowerProxy : DispatchProxy
    {
        public object? Snapshot { get; set; }

        protected override object? Invoke(MethodInfo? method, object?[]? args) =>
            method?.Name == "Find" ? Snapshot : throw new NotSupportedException();
    }

    private sealed class Marker : ITransactionParticipant
    {
        public bool CommitCanFail => false;

        public Func<Task>? Commit { get; init; }

        public ValueTask PrepareAsync(CancellationToken ct) => ValueTask.CompletedTask;

        public async ValueTask CommitAsync(CancellationToken ct)
        {
            if (Commit is not null) await Commit();
        }

        public ValueTask RollbackAsync(CancellationToken ct) => ValueTask.CompletedTask;
    }
}
