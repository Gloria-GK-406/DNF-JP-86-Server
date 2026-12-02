using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Application.Activities;
using Dfo.Server.Application.Sessions.Lifecycle;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dfo.Server.Application.Tests.Sessions.Lifecycle;

/// <summary>
/// RQ-004 / RQ-005 mechanism (AC-004, AC-005): the coordinator owns every boundary, a failed step costs only
/// itself, and what settled is delivered.
/// </summary>
/// <remarks>
/// The participants here are test doubles: a durable step writes through <see cref="Store"/>, which joins the
/// ambient transaction the way a domain store does, so commits and rollbacks are what the store's marker saw.
/// </remarks>
[Trait("Category", "Unit")]
public sealed class SessionDepartureCoordinatorTests
{
    internal static readonly SelectedSessionIdentity Leaver = Session(1);
    private static readonly SelectedSessionIdentity Peer = Session(2);

    internal static SelectedSessionIdentity Session(int id) =>
        SelectedSessionIdentity.Create(new(id), new(id), new($"departure:{id}"), 1, 10011);

    [Fact]
    public async Task A_failed_durable_participant_rolls_back_alone_and_only_its_notices_are_dropped()
    {
        var world = new Departures();
        var failure = new IOException("tower");
        var coordinator = world.Coordinator(
            Step.In(SessionDepartureSlots.PositionPersistence, world.Write("position"), world.Notify("position")),
            Step.In(SessionDepartureSlots.IllusionTower, world.Write("tower"), world.Notify("tower"), _ => throw failure),
            Step.In(SessionDepartureSlots.GeneralDurable, world.Write("general"), world.Notify("general")));

        var error = await Assert.ThrowsAsync<SessionDepartureFailure>(() => world.RunAsync(coordinator));

        Assert.Same(failure, Assert.Single(error.InnerExceptions));
        Assert.Equal(["position", "general"], world.Store.Committed);
        Assert.Equal(["tower"], world.Store.RolledBack);
        Assert.Equal(["position", "general"], Names(world.Delivered));
        Assert.Equal(["position", "general"], Names(error.Notices));
        Assert.Equal(["end", "release", "clear"], world.Log.Where(entry => entry is "end" or "release" or "clear"));
    }

    [Fact]
    public async Task A_failed_runtime_participant_drops_its_notices_and_the_others_still_run()
    {
        var world = new Departures();
        var coordinator = world.Coordinator(
            Step.In(SessionDepartureSlots.Party, world.Notify("party"), _ => throw new InvalidDataException("party")),
            Step.In(SessionDepartureSlots.Conversation, world.Notify("conversation")));

        var error = await Assert.ThrowsAsync<SessionDepartureFailure>(() => world.RunAsync(coordinator));

        Assert.IsType<InvalidDataException>(Assert.Single(error.InnerExceptions));
        Assert.Equal(["conversation"], Names(world.Delivered));
    }

    [Theory]
    [InlineData(SessionDepartureTransaction.Runtime)]
    [InlineData(SessionDepartureTransaction.Durable)]
    public async Task A_participant_that_opens_a_transaction_fails_and_counts(SessionDepartureTransaction policy)
    {
        var world = new Departures();
        var slot = policy == SessionDepartureTransaction.Runtime ? SessionDepartureSlots.GeneralRuntime : SessionDepartureSlots.GeneralDurable;
        var coordinator = world.Coordinator(
            Step.In(slot, world.Notify("opener"), async _ =>
            {
                await using var own = world.Scope.Begin();
                await own.CommitAsync(default);
            }),
            Step.In(SessionDepartureSlots.PositionPersistence, world.Write("position"), world.Notify("position")));

        var error = await Assert.ThrowsAsync<SessionDepartureFailure>(() => world.RunAsync(coordinator));

        Assert.IsType<ParticipantTransactionFenceException>(Assert.Single(error.InnerExceptions));
        Assert.Equal(["position"], world.Store.Committed);
        Assert.Equal(["position"], Names(world.Delivered));
    }

    [Fact]
    public async Task A_tolerated_departure_failure_still_counts_when_it_violates_the_transaction_fence()
    {
        var world = new Departures();
        var failure = new Step(async _ => { await using var own = world.Scope.Begin(); })
        {
            OnFailed = (_, _) => false,
        };
        var coordinator = world.Coordinator(
            new Participant(SessionDepartureSlots.GeneralRuntime, _ => ValueTask.FromResult<ISessionDepartureAction?>(failure)),
            Step.In(SessionDepartureSlots.PositionPersistence, world.Write("position")));

        var error = await Assert.ThrowsAsync<SessionDepartureFailure>(() => world.RunAsync(coordinator));

        Assert.IsType<ParticipantTransactionFenceException>(Assert.Single(error.InnerExceptions));
        Assert.Equal(["position"], world.Store.Committed);
        Assert.Equal(["end", "release", "clear"], world.Log.Where(entry => entry is "end" or "release" or "clear"));
    }

    [Fact]
    public async Task Sampling_may_read_a_snapshot_but_not_open_a_transaction()
    {
        var world = new Departures();
        var snapshotRead = false;
        var opener = new Participant(SessionDepartureSlots.GeneralRuntime, async _ =>
        {
            await using var own = world.Scope.Begin(readOnly: true);
            return null;
        });
        var reader = new Participant(SessionDepartureSlots.GeneralRuntime, async _ =>
        {
            await using var snapshot = world.Scope.BeginSnapshot();
            snapshotRead = true;
            return new Step(world.Notify("reader"));
        });

        var error = await Assert.ThrowsAsync<SessionDepartureFailure>(() => world.RunAsync(world.Coordinator(opener, reader)));

        Assert.IsType<ParticipantTransactionFenceException>(Assert.Single(error.InnerExceptions));
        Assert.True(snapshotRead);
        Assert.Equal(["reader"], Names(world.Delivered));
    }

    [Fact]
    public async Task The_refusal_ends_with_the_departure()
    {
        var world = new Departures();
        var coordinator = world.Coordinator(Step.In(SessionDepartureSlots.GeneralRuntime, world.Notify("one")));

        await TestGameplay.RunAsync(async () =>
        {
            var plan = await coordinator.CaptureAsync(Leaver, notifyOwner: false);
            await coordinator.DepartAsync(plan, new OpenFootprint(), CancellationToken.None);
            await using var after = world.Scope.Begin();
            await after.CommitAsync(default);
        });

        Assert.Equal(["one"], Names(world.Delivered));
    }

    [Fact]
    public async Task Inside_an_open_transaction_a_departure_is_refused_before_anything_is_sampled_or_changed()
    {
        var world = new Departures();
        var sampled = 0;
        var coordinator = world.Coordinator(new Participant(SessionDepartureSlots.PositionPersistence, _ =>
        {
            sampled++;
            return ValueTask.FromResult<ISessionDepartureAction?>(new Step(world.Write("position")));
        }));

        await TestGameplay.RunAsync(async () =>
        {
            await using (var outer = world.Scope.Begin())
            {
                await Assert.ThrowsAsync<InvalidOperationException>(() => coordinator.CaptureAsync(Leaver, notifyOwner: true).AsTask());
                await outer.CommitAsync(default);
            }

            var plan = await coordinator.CaptureAsync(Leaver, notifyOwner: true);
            await using (var outer = world.Scope.Begin())
            {
                await Assert.ThrowsAsync<InvalidOperationException>(() =>
                    coordinator.DepartAsync(plan, new OpenFootprint(), CancellationToken.None).AsTask());
                await outer.CommitAsync(default);
            }
        });

        Assert.Equal(1, sampled);
        Assert.Empty(world.Store.Committed);
        Assert.Empty(world.Log);
        Assert.Null(world.Delivered);
    }

    [Fact]
    public async Task A_next_step_runs_after_its_predecessor_committed_in_a_transaction_of_its_own()
    {
        var world = new Departures();
        var transactions = new List<IDomainTransaction>();
        var settle = new Step(async context =>
        {
            Assert.Equal(["seat"], world.Store.Committed);
            transactions.Add(world.Scope.Current!);
            await world.Write("settle")(context);
            context.Notify(new Notice("settled"));
        });
        var coordinator = world.Coordinator(Step.In(SessionDepartureSlots.PvpRoom, async context =>
        {
            transactions.Add(world.Scope.Current!);
            await world.Write("seat")(context);
            context.Notify(new Notice("seat"));
            context.Then(settle);
        }));

        await world.RunAsync(coordinator);

        Assert.Equal(["seat", "settle"], world.Store.Committed);
        Assert.Equal(2, transactions.Count);
        Assert.NotSame(transactions[0], transactions[1]);
        Assert.Equal(["seat", "settled"], Names(world.Delivered));
    }

    [Fact]
    public async Task A_failure_the_participant_handles_is_not_counted_and_what_it_hands_over_runs()
    {
        var world = new Departures();
        var after = new Step(world.Write("after"), world.Notify("after"));
        var failing = new Step(world.Write("failing"), world.Notify("dropped"), _ => throw new IOException("settle"))
        {
            OnFailed = (_, context) =>
            {
                context.Notify(new Notice("handled"));
                context.Then(after);
                return false;
            },
        };
        var coordinator = world.Coordinator(Step.In(SessionDepartureSlots.PvpRoom, world.Write("seat"), context =>
        {
            context.Then(failing);
            return ValueTask.CompletedTask;
        }));

        await world.RunAsync(coordinator);

        Assert.Equal(["seat", "after"], world.Store.Committed);
        Assert.Equal(["failing"], world.Store.RolledBack);
        Assert.Equal(["handled", "after"], Names(world.Delivered));
    }

    [Fact]
    public async Task A_failure_still_counted_keeps_what_the_participant_handed_over()
    {
        var world = new Departures();
        var uncertain = new IOException("uncertain");
        var step = new Step(world.Notify("dropped"), _ => throw uncertain)
        {
            OnFailed = (_, context) =>
            {
                context.Notify(new Notice("departed"));
                return true;
            },
        };
        var coordinator = world.Coordinator(Step.In(SessionDepartureSlots.PvpRoom, step));

        var error = await Assert.ThrowsAsync<SessionDepartureFailure>(() => world.RunAsync(coordinator));

        Assert.Same(uncertain, Assert.Single(error.InnerExceptions));
        Assert.Equal(["departed"], Names(world.Delivered));
    }

    [Fact]
    public async Task A_step_that_leaves_its_transaction_rollback_only_fails()
    {
        var world = new Departures();
        var coordinator = world.Coordinator(Step.In(SessionDepartureSlots.DungeonRun, world.Write("run"), world.Notify("run"), _ =>
        {
            world.Scope.Current!.RequireRollback();
            return ValueTask.CompletedTask;
        }));

        var error = await Assert.ThrowsAsync<SessionDepartureFailure>(() => world.RunAsync(coordinator));

        Assert.IsType<InvalidOperationException>(Assert.Single(error.InnerExceptions));
        Assert.Empty(world.Store.Committed);
        Assert.Equal(["run"], world.Store.RolledBack);
        Assert.Empty(world.Delivered!);
    }

    [Fact]
    public async Task Participants_sample_and_run_in_slot_order_whatever_their_registration_order()
    {
        var world = new Departures();
        var coordinator = world.Coordinator(
            world.Logged("general", SessionDepartureSlots.GeneralRuntime),
            world.Logged("position", SessionDepartureSlots.PositionPersistence),
            world.Logged("conversation", SessionDepartureSlots.Conversation),
            world.Logged("party", SessionDepartureSlots.Party));

        await world.RunAsync(coordinator);

        Assert.Equal(
            ["sample position", "sample party", "sample conversation", "sample general",
                "run position", "run party", "run conversation", "run general", "end", "release", "clear"],
            world.Log);
    }

    [Fact]
    public async Task A_participant_whose_sampling_fails_counts_and_runs_nothing()
    {
        var world = new Departures();
        var broken = new Participant(SessionDepartureSlots.ExpertStore, _ => throw new InvalidDataException("sample"));

        var error = await Assert.ThrowsAsync<SessionDepartureFailure>(() =>
            world.RunAsync(world.Coordinator(broken, Step.In(SessionDepartureSlots.Party, world.Notify("party")))));

        Assert.IsType<InvalidDataException>(Assert.Single(error.InnerExceptions));
        Assert.Equal(["party"], Names(world.Delivered));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_session_ends_after_every_participant_and_keeps_a_successors_containers(bool successor)
    {
        var world = new Departures { Successor = successor ? Session(9) : null };

        await world.RunAsync(world.Coordinator(world.Logged("party", SessionDepartureSlots.Party)));

        Assert.Equal(successor ? ["sample party", "run party", "end", "release"] : ["sample party", "run party", "end", "release", "clear"],
            world.Log);
    }

    [Fact]
    public async Task A_failed_end_counts_and_the_rest_of_the_end_still_runs()
    {
        var world = new Departures { EndFails = true };

        var error = await Assert.ThrowsAsync<SessionDepartureFailure>(() =>
            world.RunAsync(world.Coordinator(Step.In(SessionDepartureSlots.Party, world.Notify("party")))));

        Assert.Single(error.InnerExceptions);
        Assert.Equal(["release", "clear"], world.Log);
        Assert.Equal(["party"], Names(world.Delivered));
    }

    /// <summary>
    /// The fixed end removes every activity the leaving session holds, whatever its steps did, and nothing another
    /// session holds: a later generation of the character, or someone else.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_end_removes_the_leavers_activities_alone_even_when_steps_and_the_rest_of_the_end_fail(bool failing)
    {
        var world = new Departures { EndFails = failing };
        var successor = Leaver with { ConnectionGeneration = 2 };
        TestGameplay.Run(() =>
        {
            world.Activities.Hold(CharacterActivity.TradeAccepted | CharacterActivity.RaidRecruitment, Leaver, ActivityWrite.Immediate);
            world.Activities.Hold(CharacterActivity.OrdinaryDungeon | CharacterActivity.DuelSeat, Leaver.CharacterId, Leaver,
                ActivityWrite.Immediate);
            world.SelectedLeaver = successor;
            world.Activities.Hold(CharacterActivity.IllusionTowerSeat, Leaver.CharacterId, successor, ActivityWrite.Immediate);
            world.Activities.Hold(CharacterActivity.StreetAssaultBattle, successor, ActivityWrite.Immediate);
            world.Activities.Hold(CharacterActivity.TradeUnaccepted, Peer, ActivityWrite.Immediate);
            world.Activities.Hold(CharacterActivity.OrdinaryRun, Peer.CharacterId, Peer, ActivityWrite.Immediate);
        });
        // A step that fails keeps its owner's occupancy; the store forgets the session all the same.
        var coordinator = world.Coordinator(failing
            ? [Step.In(SessionDepartureSlots.GeneralDurable, world.Write("general"), _ => throw new IOException("general"))]
            : [Step.In(SessionDepartureSlots.Party, world.Notify("party"))]);

        if (failing) Assert.Equal(2, (await Assert.ThrowsAsync<SessionDepartureFailure>(() => world.RunAsync(coordinator))).InnerExceptions.Count);
        else await world.RunAsync(coordinator);

        var everything = CharacterActivityReading.All;
        Assert.Equal(CharacterActivity.IllusionTowerSeat, world.Activities.Read(Leaver, everything));
        Assert.Equal(CharacterActivity.IllusionTowerSeat, world.Activities.ReadCharacter(Leaver.CharacterId, CharacterActivityKeys.ByCharacter));
        Assert.Equal(CharacterActivity.IllusionTowerSeat | CharacterActivity.StreetAssaultBattle, world.Activities.Read(successor, everything));
        Assert.Equal(CharacterActivity.TradeUnaccepted | CharacterActivity.OrdinaryRun, world.Activities.Read(Peer, everything));
    }

    [Fact]
    public async Task A_delivery_failure_propagates_alone_or_joins_the_step_failures()
    {
        var alone = new Departures { DeliveryFails = new IOException("delivery") };
        Assert.Same(alone.DeliveryFails, await Assert.ThrowsAsync<IOException>(() =>
            alone.RunAsync(alone.Coordinator(Step.In(SessionDepartureSlots.Party, alone.Notify("party"))))));

        var joined = new Departures { DeliveryFails = new IOException("delivery") };
        var step = new InvalidDataException("step");
        var error = await Assert.ThrowsAsync<SessionDepartureFailure>(() => joined.RunAsync(joined.Coordinator(
            Step.In(SessionDepartureSlots.Party, joined.Notify("party")),
            Step.In(SessionDepartureSlots.Conversation, _ => throw step))));
        Assert.Equal<Exception>([step, joined.DeliveryFails!], error.InnerExceptions);
        Assert.Equal(["party"], Names(error.Notices));
    }

    [Fact]
    public async Task Sampling_fixes_the_owners_and_a_plan_runs_once()
    {
        var world = new Departures();
        var coordinator = world.Coordinator(new Participant(SessionDepartureSlots.BossTower, capture =>
        {
            Assert.True(capture.NotifiesOwner);
            capture.Affects(Peer);
            return ValueTask.FromResult<ISessionDepartureAction?>(new Step(world.Notify("tower")));
        }));

        await TestGameplay.RunAsync(async () =>
        {
            var plan = await coordinator.CaptureAsync(Leaver, notifyOwner: true);
            Assert.Equal(new HashSet<SelectedSessionIdentity> { Leaver, Peer }, plan.Owners.ToHashSet());
            await coordinator.DepartAsync(plan, new OpenFootprint(), CancellationToken.None);
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                coordinator.DepartAsync(plan, new OpenFootprint(), CancellationToken.None).AsTask());
        });
    }

    [Fact]
    public async Task A_step_hands_over_nothing_once_it_has_ended()
    {
        var world = new Departures();
        ISessionDepartureContext? kept = null;
        await world.RunAsync(world.Coordinator(Step.In(SessionDepartureSlots.Party, context =>
        {
            kept = context;
            return ValueTask.CompletedTask;
        })));

        Assert.Throws<ParticipantContextException>(() => kept!.Notify(new Notice("late")));
        Assert.Throws<ParticipantContextException>(() => kept!.Then(new Step()));
    }

    [Fact]
    public void A_participant_in_a_slot_outside_the_table_is_refused_when_the_coordinator_is_built()
    {
        var world = new Departures();
        var stray = new SessionDepartureSlot(nameof(SessionDepartureSlots.Party), SessionDepartureTransaction.Runtime);

        var error = Assert.Throws<InvalidOperationException>(() => world.Coordinator(Step.In(stray)));

        Assert.Contains(nameof(SessionDepartureSlots.Ordered), error.Message, StringComparison.Ordinal);
    }

    private static string[] Names(IEnumerable<ISessionDepartureNotice>? notices) =>
        [.. (notices ?? []).Cast<Notice>().Select(notice => notice.Name)];

    internal sealed record Notice(string Name) : ISessionDepartureNotice;

    /// <summary>A participant whose sampling is given, for slot, order and sampling cases.</summary>
    internal sealed class Participant(
        SessionDepartureSlot slot, Func<SessionDepartureCapture, ValueTask<ISessionDepartureAction?>> sample) : ISessionDepartureParticipant
    {
        public SessionDepartureSlot Slot { get; } = slot;

        public ValueTask<ISessionDepartureAction?> CaptureAsync(SessionDepartureCapture capture, CancellationToken cancellationToken) =>
            sample(capture);
    }

    /// <summary>One step built from parts run in order; <see cref="In"/> also makes the participant that returns it.</summary>
    internal sealed record Step(params Func<ISessionDepartureContext, ValueTask>[] Parts) : ISessionDepartureAction
    {
        public Func<Exception, ISessionDepartureContext, bool>? OnFailed { get; init; }

        public static Participant In(SessionDepartureSlot slot, params Func<ISessionDepartureContext, ValueTask>[] parts) =>
            new(slot, _ => ValueTask.FromResult<ISessionDepartureAction?>(new Step(parts)));

        public static Participant In(SessionDepartureSlot slot, Step step) =>
            new(slot, _ => ValueTask.FromResult<ISessionDepartureAction?>(step));

        public async ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken)
        {
            foreach (var part in Parts) await part(context);
        }

        public bool Failed(Exception error, ISessionDepartureContext context) => OnFailed?.Invoke(error, context) ?? true;
    }

    /// <summary>The coordinator over test doubles for its fixed end and its delivery.</summary>
    internal sealed class Departures : ISessionDepartureNoticeDelivery
    {
        public DomainTransactionScope Scope { get; } = TestRequired.TransactionScope();

        public Store Store { get; }

        public List<string> Log { get; } = [];

        public List<ISessionDepartureNotice>? Delivered { get; private set; }

        public SelectedSessionIdentity? Successor { get; init; }

        public SelectedSessionIdentity SelectedLeaver { get; set; } = Leaver;

        public bool EndFails { get; init; }

        public Exception? DeliveryFails { get; init; }

        public Departures()
        {
            Store = new Store(Scope);
            Sessions = TestRequired.Absent<ISelectedSessionDomainService>((method, args) => method.Name switch
            {
                nameof(ISelectedSessionDomainService.ReleaseExact) => Logged<object?>("release", true),
                nameof(ISelectedSessionDomainService.Find) when Equals(args![0], Leaver.AccountId) => SelectedLeaver,
                nameof(ISelectedSessionDomainService.Find) when Equals(args![0], Peer.AccountId) => Peer,
                nameof(ISelectedSessionDomainService.FindByCharacter) => Successor,
                _ => null,
            });
            Activities = new CharacterActivityStore(Scope, Sessions);
        }

        public ISelectedSessionDomainService Sessions { get; }

        /// <summary>The store whose entries the fixed end removes; nothing in it unless a case writes it.</summary>
        public CharacterActivityStore Activities { get; }

        public SessionDepartureCoordinator Coordinator(params ISessionDepartureParticipant[] participants) =>
            new(participants, Scope, Sessions,
                TestRequired.Absent<IOnlineCharacterRuntimeDomainService>((method, _) =>
                {
                    if (method.Name != nameof(IOnlineCharacterRuntimeDomainService.EndExact)) return null;
                    if (EndFails) throw new InvalidOperationException("end");
                    return Logged<object?>("end", true);
                }),
                TestRequired.Absent<ICharacterContainerDomainService>((method, _) =>
                    method.Name == nameof(ICharacterContainerDomainService.Clear) ? Logged<object?>("clear", new object()) : null),
                Activities,
                this,
                TestRequired.SessionSafety(Sessions),
                NullLogger<SessionDepartureCoordinator>.Instance);

        /// <summary>Samples and departs as one job, the way the command capability does.</summary>
        public Task RunAsync(SessionDepartureCoordinator coordinator, bool notifyOwner = true) =>
            TestGameplay.RunAsync(async () =>
            {
                var plan = await coordinator.CaptureAsync(Leaver, notifyOwner);
                await coordinator.DepartAsync(plan, new OpenFootprint(), CancellationToken.None);
            });

        public Func<ISessionDepartureContext, ValueTask> Write(string key) => _ =>
        {
            Store.Write(key);
            return ValueTask.CompletedTask;
        };

        public Func<ISessionDepartureContext, ValueTask> Notify(string name) => context =>
        {
            context.Notify(new Notice(name));
            return ValueTask.CompletedTask;
        };

        public Participant Logged(string name, SessionDepartureSlot slot) => new(slot, _ =>
        {
            Log.Add("sample " + name);
            return ValueTask.FromResult<ISessionDepartureAction?>(new Step(_ =>
            {
                Log.Add("run " + name);
                return ValueTask.CompletedTask;
            }));
        });

        public ValueTask DeliverAsync(IReadOnlyList<ISessionDepartureNotice> notices, CancellationToken cancellationToken)
        {
            Delivered = [.. notices];
            return DeliveryFails is { } error ? ValueTask.FromException(error) : ValueTask.CompletedTask;
        }

        private T Logged<T>(string entry, T answer)
        {
            Log.Add(entry);
            return answer;
        }
    }

    /// <summary>A domain store stand-in: each write joins the ambient transaction as one participant.</summary>
    internal sealed class Store(DomainTransactionScope scope)
    {
        public List<string> Committed { get; } = [];

        public List<string> RolledBack { get; } = [];

        public void Write(string key)
        {
            var transaction = scope.Current ?? throw new InvalidOperationException("A durable write needs a transaction.");
            transaction.Enlist(key, () => new Marker(this, key));
        }

        private sealed class Marker(Store store, string key) : ITransactionParticipant
        {
            public bool CommitCanFail => false;

            public ValueTask PrepareAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

            public ValueTask CommitAsync(CancellationToken cancellationToken)
            {
                store.Committed.Add(key);
                return ValueTask.CompletedTask;
            }

            public ValueTask RollbackAsync(CancellationToken cancellationToken)
            {
                store.RolledBack.Add(key);
                return ValueTask.CompletedTask;
            }
        }
    }

    /// <summary>A footprint that holds nothing back; the command capability's own is tested there.</summary>
    internal sealed class OpenFootprint : IEffectFootprintRecorder
    {
        public void DemandEffects(EffectFootprintOwner owner) { }

        public void RecordEffects(EffectFootprintOwner owner, IReadOnlyList<AppliedEffect> applied) { }

        public void DemandActive(SelectedSessionIdentity owner) { }

        public void RecordInventorySlots(SelectedSessionIdentity owner, IReadOnlyList<BusinessSlot> slots) { }

        public void RecordRentalState(SelectedSessionIdentity owner) { }
    }
}
