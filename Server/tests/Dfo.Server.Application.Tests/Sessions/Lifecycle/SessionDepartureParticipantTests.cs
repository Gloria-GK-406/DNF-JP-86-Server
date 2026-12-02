using System.Collections.Immutable;
using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Raids;
using Dfo.Server.Abstractions.Relations;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Application.Characters;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Pvp;
using Dfo.Server.Application.Relations;
using Dfo.Server.Application.Sessions.Lifecycle;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Application.World;
using Dfo.Server.Application.World.IllusionTower;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Parties;
using Dfo.Server.Data.Raids;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.GuildPresence;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using static Dfo.Server.Application.Tests.Sessions.Lifecycle.SessionDepartureCoordinatorTests;
using static Dfo.Server.Application.Tests.Sessions.SessionDepartureHarness;

namespace Dfo.Server.Application.Tests.Sessions.Lifecycle;

/// <summary>
/// What each production participant samples, what it does when it runs, and that a departure run again, or of a session
/// already replaced, changes nothing that is not that exact session's (RQ-007).
/// </summary>
[Trait("Category", "Unit")]
public sealed class SessionDepartureParticipantTests
{
    // ---- a departure run again ----------------------------------------------------------------------------------------

    [Fact]
    public async Task A_second_departure_of_the_same_session_changes_and_announces_nothing()
    {
        var (world, around) = await SessionDepartureWorlds.WorldAsync();
        await using var _ = world;

        var first = await DepartAsync(world, around.Leaver);
        var frames = SessionDepartureWorlds.Frames(world);
        var announced = SessionDepartureWorlds.Announced(world);
        var second = await DepartAsync(world, around.Leaver);

        Assert.NotEmpty(first);
        Assert.Empty(second);
        Assert.Equal(frames, SessionDepartureWorlds.Frames(world));
        Assert.Equal(announced, SessionDepartureWorlds.Announced(world));
        Assert.Single(world.Positions.Committed);
        Assert.Single(TowerStandIn.LeavesOf(world.IllusionTower));
        Assert.Single(TowerStandIn.LeavesOf(world.BossTower));
        Assert.Single(world.Sinks.Illusion);
        Assert.Single(world.Sinks.Boss);
        Assert.Single(PvpRoomStandIn.DeparturesOf(world.PvpRooms));
        Assert.Single(world.Sinks.Pvp);
    }

    /// <summary>
    /// A session whose character was selected again elsewhere still gives up what it held as that exact session -- its
    /// store, its tower runs, its duel seat, its conversation -- but the character's party, place, containers and
    /// presence are the successor's and stay; nobody is told the character left.
    /// </summary>
    [Fact]
    public async Task A_departure_of_a_replaced_session_leaves_the_successor_alone()
    {
        var (world, around) = await SessionDepartureWorlds.WorldAsync();
        await using var _ = world;
        var leaver = around.Leaver;
        SelectedSessionIdentity successor = null!;
        await world.RunAsync(() =>
        {
            var context = world.Connect("Game:successor", leaver.AccountId);
            Assert.True(world.State.TryGetByConnection(context.ConnectionId, out var user));
            successor = SelectedSessionIdentity.Create(leaver.AccountId, leaver.CharacterId, context.ConnectionId, user!.Generation,
                ListenerPort);
            Assert.Equal(leaver, world.Sessions.Select(successor));
            world.Sessions.EnterWorld(successor);
            world.Runtime.Begin(successor, world.Area, new CharacterPositionState(world.Area.TownId, world.Area.AreaId, 1, 2, 0), true, 100);
        });

        var notices = await DepartAsync(world, leaver, notifyOwner: false);

        Assert.Equal(successor, world.Sessions.FindByCharacter(leaver.CharacterId));
        Assert.True(world.Sessions.IsInWorld(successor));
        Assert.NotNull(world.Runtime.PositionOf(successor));
        Assert.Equal(successor, world.Locations.Find(leaver.CharacterId)?.Session);
        Assert.NotNull(world.Containers.FindContainer(leaver.CharacterId, InventoryContainerType.Main));
        Assert.NotEqual(PartyKeyKind.Virtual, world.Parties.KeyOf(leaver.CharacterId).Kind);
        Assert.Empty(world.Positions.Committed);

        Assert.False(world.Stores.HasOpenStore(leaver));
        Assert.Single(TowerStandIn.LeavesOf(world.IllusionTower));
        Assert.Single(PvpRoomStandIn.DeparturesOf(world.PvpRooms));
        Assert.Null(world.Conversations.Find(around.Conversation));
        Assert.DoesNotContain(notices, notice => notice is TownPeerDepartureNotice or Abstractions.Parties.PartyDepartureNotice
            or FriendDepartureNotice or RecentPartnerDepartureNotice or Abstractions.Guilds.GuildDepartureNotice);
        Assert.DoesNotContain(world.Projections.Published, entry => entry.Notification is FriendWentOffline or GuildMemberPresenceChanged
            || entry.Notification is SessionCleanupAnnounced announced
                && announced.Notices.Any(notice => notice.Kind == SelectedSessionCleanupNoticeKind.TownDeparture));
    }

    private static async Task<IReadOnlyList<ISessionDepartureNotice>> DepartAsync(SessionDepartureHarness world,
        SelectedSessionIdentity leaver, bool notifyOwner = true)
    {
        IReadOnlyList<ISessionDepartureNotice> notices = [];
        await world.RunAsync(async () =>
        {
            var departure = world.ComposeSessionDeparture();
            await SessionDepartureWorlds.RequestAsync(world, leaver, async context =>
                notices = (await departure.DepartAsync(context, leaver, notifyOwner, CancellationToken.None)).Notices);
        });
        await world.Xo.SettledAsync();
        return notices;
    }

    // ---- position ---------------------------------------------------------------------------------------------------

    [Fact]
    public async Task A_channel_that_keeps_no_positions_stores_none_and_a_missing_store_fails_the_participant()
    {
        var transient = new SelectedSessionPositionDepartureParticipant(Standing(),
            Channel(transient: true), [TestRequired.Absent<ISelectedSessionPositionPersistence>()]);
        Assert.Null(await transient.CaptureAsync(new(Leaver, true), CancellationToken.None));

        var world = new Departures();
        var missing = new SelectedSessionPositionDepartureParticipant(Standing(), Channel(transient: false), []);
        var failure = await Assert.ThrowsAsync<SessionDepartureFailure>(() => world.RunAsync(world.Coordinator(missing)));
        Assert.Contains("persistence is unavailable", Assert.Single(failure.InnerExceptions).Message, StringComparison.Ordinal);

        var nowhere = new SelectedSessionPositionDepartureParticipant(
            TestRequired.Absent<IOnlineCharacterRuntimeDomainService>(), Channel(transient: false), []);
        Assert.Null(await nowhere.CaptureAsync(new(Leaver, true), CancellationToken.None));

        static IOnlineCharacterRuntimeDomainService Standing() => TestRequired.Absent<IOnlineCharacterRuntimeDomainService>((method, _) =>
            method.Name == nameof(IOnlineCharacterRuntimeDomainService.PositionOf) ? new CharacterPositionState(1, 2, 3, 4, 0) : null);

        static IChannelEntryDomainService Channel(bool transient) => TestRequired.Absent<IChannelEntryDomainService>((method, _) =>
            method.Name == nameof(IChannelEntryDomainService.ResolveAsync)
                ? ValueTask.FromResult(StubChannelEntryPolicy.GeneralChannel with { Kind = transient ? ChannelEntryKind.SaintHorn : ChannelEntryKind.General })
                : null);
    }

    // ---- towers ------------------------------------------------------------------------------------------------------

    /// <summary>The run's other members are sampled into the footprint; one failing sink neither stops nor hides another.</summary>
    [Fact]
    public async Task A_tower_departure_reaches_every_sink_and_a_failing_sink_fails_the_departure()
    {
        var world = new Departures();
        var member = Session(2);
        var tower = TowerStandIn.Create<IIllusionTowerDomainService>(world.Scope,
            (run, _) => ValueTask.FromResult(new TowerActionResult(true, (IllusionTowerSnapshot)run)));
        TowerStandIn.Seat(tower, new IllusionTowerSnapshot(Guid.NewGuid(), 11001,
            [new TowerMember(Leaver, 0, true, false), new TowerMember(member, 1, false, false)],
            new TowerRoomSnapshot(1, 1, 0, 7, TowerRoomPhase.Fighting, [], [], ImmutableHashSet<CharacterId>.Empty), [], null,
            DateTimeOffset.UnixEpoch));
        var broken = new IOException("sink");
        var reached = new List<TowerActionResult>();
        var participant = new IllusionTowerDepartureParticipant(tower,
            [new Sink(_ => throw broken), new Sink(action => reached.Add(action))]);

        var capture = new SessionDepartureCapture(Leaver, true);
        Assert.NotNull(await participant.CaptureAsync(capture, CancellationToken.None));
        Assert.Equal([Leaver, member], capture.Affected.Order(Comparer<SelectedSessionIdentity>.Create(
            (left, right) => left.CharacterId.Value.CompareTo(right.CharacterId.Value))));

        var failure = await Assert.ThrowsAsync<SessionDepartureFailure>(() => world.RunAsync(world.Coordinator(participant)));

        Assert.Same(broken, Assert.Single(failure.InnerExceptions));
        Assert.True(Assert.Single(reached).Changed);
        Assert.Equal(new Leave(Leaver, true, true), Assert.Single(TowerStandIn.LeavesOf(tower)));
    }

    private sealed class Sink(Action<TowerActionResult> departed) : IIllusionTowerDepartureSink
    {
        public ValueTask DepartedAsync(TowerActionResult action, CancellationToken cancellationToken)
        {
            departed(action);
            return ValueTask.CompletedTask;
        }
    }

    // ---- duel room ---------------------------------------------------------------------------------------------------

    [Fact]
    public async Task A_duel_departure_with_nothing_to_settle_reaches_the_sinks_unsettled()
    {
        var duel = new Duel(settlementDue: false);

        await duel.World.RunAsync(duel.World.Coordinator(duel.Participant));

        Assert.Equal([(PvpRoomChangeKind.Left, (PvpSettlementOutcome?)null)], duel.Sunk);
        Assert.Equal(0, duel.Settlements);
    }

    [Fact]
    public async Task A_duel_departure_that_settles_hands_the_settlement_on()
    {
        var settled = new PvpSettlementOutcome.NotPending();
        var duel = new Duel(settlementDue: true) { Settle = () => ValueTask.FromResult<PvpSettlementOutcome>(settled) };

        await duel.World.RunAsync(duel.World.Coordinator(duel.Participant));

        Assert.Equal([(PvpRoomChangeKind.Left, (PvpSettlementOutcome?)settled)], duel.Sunk);
        Assert.Equal(1, duel.Settlements);
    }

    /// <summary>The deadline scheduler retries an ordinary failure, so the departure itself succeeds.</summary>
    [Fact]
    public async Task A_duel_settlement_that_fails_is_left_to_the_scheduler_and_the_departure_still_goes_out()
    {
        var duel = new Duel(settlementDue: true) { Settle = () => throw new IOException("settle") };

        await duel.World.RunAsync(duel.World.Coordinator(duel.Participant));

        Assert.Equal([(PvpRoomChangeKind.Left, (PvpSettlementOutcome?)null)], duel.Sunk);
    }

    [Fact]
    public async Task A_duel_settlement_of_unknown_outcome_hands_the_departure_on_unsettled_and_fails()
    {
        var uncertain = new TransactionOutcomeUncertainException(TransactionUncertaintyReason.RollbackFailure, "unknown",
            new IOException("commit"));
        var duel = new Duel(settlementDue: true) { Settle = () => throw uncertain };

        var failure = await Assert.ThrowsAsync<SessionDepartureFailure>(() => duel.World.RunAsync(duel.World.Coordinator(duel.Participant)));

        Assert.Same(uncertain, Assert.Single(failure.InnerExceptions));
        Assert.Equal([(PvpRoomChangeKind.Left, (PvpSettlementOutcome?)null)], duel.Sunk);
    }

    [Fact]
    public async Task A_failing_duel_sink_fails_the_departure_after_the_others_heard_it()
    {
        var broken = new IOException("sink");
        var duel = new Duel(settlementDue: false, failingSink: broken);

        var failure = await Assert.ThrowsAsync<SessionDepartureFailure>(() => duel.World.RunAsync(duel.World.Coordinator(duel.Participant)));

        Assert.Same(broken, Assert.Single(failure.InnerExceptions));
        Assert.Equal([(PvpRoomChangeKind.Left, (PvpSettlementOutcome?)null)], duel.Sunk);
    }

    [Fact]
    public async Task A_session_holding_no_seat_has_no_duel_departure_and_the_room_members_are_its_footprint()
    {
        var duel = new Duel(settlementDue: false);
        var capture = new SessionDepartureCapture(Leaver, true);
        Assert.NotNull(await duel.Participant.CaptureAsync(capture, CancellationToken.None));
        Assert.Contains(Session(2), capture.Affected);

        Assert.Null(await duel.Participant.CaptureAsync(new(Session(3), true), CancellationToken.None));
    }

    /// <summary>A room with the leaver in the first seat and a peer in the second, and what its departure did.</summary>
    private sealed class Duel
    {
        private readonly PvpRoomSnapshot room;
        private bool departed;

        public Duel(bool settlementDue, Exception? failingSink = null)
        {
            var seats = Enumerable.Repeat(PvpSeat.OpenSeat, PvpRoomSnapshot.SeatCount).ToImmutableArray()
                .SetItem(0, new PvpSeat.Taken(Leaver, PvpTeam.First, false))
                .SetItem(1, new PvpSeat.Taken(Session(2), PvpTeam.Second, false));
            var peer = Session(2);
            var match = settlementDue ? new PvpMatch(PvpMatchId.New(),
                [new(0, Leaver.CharacterId, Leaver, PvpTeam.First), new(1, peer.CharacterId, peer, PvpTeam.Second)],
                0, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch) : null;
            room = new PvpRoomSnapshot(PvpRoomId.New(), 1, StubChannelEntryPolicy.GeneralChannel, 0, [0x41], false, 0,
                PvpBattleMode.Individual, 0, seats, match is null ? PvpRoomPhase.Waiting : PvpRoomPhase.AwaitRank,
                1, PvpRoomOrigin.PlayerCreated, match);
            var departure = new PvpRoomOutcome.Changed(PvpRoomChangeKind.Left, room, null, [], TestRequired.Absent<IPvpTownMoves>())
            {
                SettlementDue = match?.Id,
            };
            var rooms = TestRequired.Absent<IPvpRoomDomainService>((method, args) => method.Name switch
            {
                nameof(IPvpRoomDomainService.FindSeated) when !departed && room.SeatOf((CharacterId)args![0]!) is not null => room,
                nameof(IPvpRoomDomainService.DepartAsync) => Depart(departure),
                _ => null,
            });
            var settlement = TestRequired.Absent<IPvpSettlementDomainService>((method, _) =>
                method.Name == nameof(IPvpSettlementDomainService.SettleAsync) ? Settled() : null);
            IPvpRoomDepartureSink[] sinks = failingSink is null
                ? [new PvpSink(Sunk)]
                : [new PvpSink([], failingSink), new PvpSink(Sunk)];
            Participant = new PvpRoomDepartureParticipant(rooms, settlement, sinks, NullLogger<PvpRoomDepartureParticipant>.Instance);
        }

        public Departures World { get; } = new();

        public PvpRoomDepartureParticipant Participant { get; }

        public Func<ValueTask<PvpSettlementOutcome>> Settle { get; init; } = () => throw new InvalidOperationException("not due");

        public int Settlements { get; private set; }

        public List<(PvpRoomChangeKind, PvpSettlementOutcome?)> Sunk { get; } = [];

        private ValueTask<PvpRoomOutcome> Depart(PvpRoomOutcome.Changed departure)
        {
            departed = true;
            return ValueTask.FromResult<PvpRoomOutcome>(departure);
        }

        private ValueTask<PvpSettlementOutcome> Settled()
        {
            Settlements++;
            return Settle();
        }
    }

    private sealed class PvpSink(List<(PvpRoomChangeKind, PvpSettlementOutcome?)> sunk, Exception? failure = null) : IPvpRoomDepartureSink
    {
        public ValueTask DepartedAsync(PvpRoomOutcome.Changed departure, PvpSettlementOutcome? settled, CancellationToken cancellationToken)
        {
            if (failure is not null) throw failure;
            sunk.Add((departure.Kind, settled));
            return ValueTask.CompletedTask;
        }
    }

    // ---- dungeon run -------------------------------------------------------------------------------------------------

    [Fact]
    public async Task A_raid_run_departure_queues_the_member_ends_its_part_then_triggers_its_departure_and_tells_the_raid()
    {
        var run = new Run(raid: true);

        await run.World.RunAsync(run.World.Coordinator(run.Participant()));

        Assert.Equal(["queue", "end", "depart", "complete"], run.Log);
        run.AssertDeparted();
    }

    /// <summary>A queue that fails does not keep the run from ending; the failure stands.</summary>
    [Fact]
    public async Task A_raid_queue_that_fails_still_ends_the_run()
    {
        var run = new Run(raid: true) { QueueFails = new IOException("queue") };

        var failure = await Assert.ThrowsAsync<SessionDepartureFailure>(() => run.World.RunAsync(run.World.Coordinator(run.Participant())));

        Assert.Same(run.QueueFails, Assert.Single(failure.InnerExceptions));
        Assert.Equal(["end", "depart", "complete"], run.Log);
        run.AssertDeparted();
    }

    [Fact]
    public async Task A_run_that_did_not_end_for_the_character_tells_nobody()
    {
        var run = new Run(raid: false) { Ends = false };

        await run.World.RunAsync(run.World.Coordinator(run.Participant()));

        Assert.Equal(["end"], run.Log);
        Assert.Empty(run.Departures.Departures);
    }

    [Fact]
    public async Task A_session_no_longer_selected_samples_no_run()
    {
        var run = new Run(raid: true);

        Assert.Null(await run.Participant(selected: false).CaptureAsync(new(Leaver, true), CancellationToken.None));
    }

    private sealed class Run
    {
        private readonly DungeonRunState state;

        public Run(bool raid)
        {
            Departures = new(_ => Log.Add("depart"));
            var layout = new DungeonLayout(32, 0, 1, 1, new(0, 0), new(0, 0), 4403, 42, new Dictionary<MazeCell, DungeonCellDefinition>());
            if (raid) layout = layout with { Mode = new DungeonRunMode.AntonRaid(new AntonRaidEntryIdentity(Guid.NewGuid(), 1, 0, 1, 0)) };
            state = new DungeonRunState(layout, new(0, 0), 4403, new HashSet<MazeCell>(), DateTimeOffset.UnixEpoch, RunId: DungeonRunId.New(),
                CurrentCellState: new(new(0, 0), 4403, 0, 1, [], []));
        }

        public Departures World { get; } = new();

        public List<string> Log { get; } = [];

        public RecordingDungeonDepartures Departures { get; }

        public Exception? QueueFails { get; init; }

        public bool Ends { get; init; } = true;

        public DungeonRunDepartureParticipant Participant(bool selected = true) => new(
            TestRequired.Absent<ISelectedSessionDomainService>((method, _) =>
                method.Name == nameof(ISelectedSessionDomainService.StandingOf) && selected
                    ? new SelectedSessionStanding(SelectedSessionPhase.InWorld, false, false)
                    : null),
            TestRequired.Absent<IDungeonRunDepartureDomainService>((method, args) => method.Name switch
            {
                nameof(IDungeonRunDepartureDomainService.Find) when args![0] is CharacterId => state,
                nameof(IDungeonRunDepartureDomainService.EndAsync) => Logged("end", ValueTask.FromResult(Ends)),
                _ => null,
            }),
            Departures,
            TestRequired.Absent<IAntonRaidDomainService>((method, _) => method.Name switch
            {
                nameof(IAntonRaidDomainService.QueueMemberDeparture) => QueueFails is { } failure ? throw failure : Logged("queue", new object()),
                nameof(IAntonRaidDomainService.CompleteMemberDeparture) => Logged("complete", true),
                _ => null,
            }));

        /// <summary>The one departure handed over names the sampled run and the leaver, whose part of it ended.</summary>
        public void AssertDeparted()
        {
            var departure = Assert.Single(Departures.Departures);
            Assert.Equal(state.RunId, departure.Run);
            Assert.Equal(DungeonDepartureReason.SessionDeparture, departure.Reason);
            Assert.Same(state, departure.Snapshot);
            Assert.Equal(new DungeonDepartingMember(Leaver.CharacterId, Leaver, Ended: true), Assert.Single(departure.Members));
        }

        private T Logged<T>(string entry, T result)
        {
            Log.Add(entry);
            return result;
        }
    }

    // ---- friends and guild -------------------------------------------------------------------------------------------

    /// <summary>A failed read costs the notice only: it is not a departure failure.</summary>
    [Fact]
    public async Task A_failed_friend_or_guild_read_drops_its_notice_and_is_no_failure()
    {
        var sessions = TestRequired.Absent<ISelectedSessionDomainService>((method, _) =>
            method.Name == nameof(ISelectedSessionDomainService.StandingOf)
                ? new SelectedSessionStanding(SelectedSessionPhase.InWorld, false, false)
                : null);
        var friends = new FriendDepartureParticipant(sessions,
            TestRequired.Absent<ICharacterRelationQueryDomainService>((method, _) =>
                method.Name == nameof(ICharacterRelationQueryDomainService.ObserversOfAsync) ? throw new IOException("friends") : null),
            TestRequired.Absent<ICharacterIdentityQueryDomainService>(), NullLogger<FriendDepartureParticipant>.Instance);
        var guild = new Application.Guilds.GuildDepartureParticipant(sessions,
            TestRequired.Absent<Abstractions.Guilds.IGuildMembershipQueryDomainService>((method, _) =>
                method.Name == nameof(Abstractions.Guilds.IGuildMembershipQueryDomainService.ReadRosterEntriesAsync)
                    ? throw new IOException("guild") : null),
            NullLogger<Application.Guilds.GuildDepartureParticipant>.Instance);

        Assert.Null(await friends.CaptureAsync(new(Leaver, true), CancellationToken.None));
        Assert.Null(await guild.CaptureAsync(new(Leaver, true), CancellationToken.None));
    }

    /// <summary>A session that never entered the world was never announced online, so its end is not announced either.</summary>
    [Fact]
    public async Task A_session_that_never_entered_the_world_tells_no_friend_or_guild()
    {
        var sessions = TestRequired.Absent<ISelectedSessionDomainService>((method, _) =>
            method.Name == nameof(ISelectedSessionDomainService.StandingOf)
                ? new SelectedSessionStanding(SelectedSessionPhase.Selected, false, false)
                : null);
        var friends = new FriendDepartureParticipant(sessions, TestRequired.Absent<ICharacterRelationQueryDomainService>(
                (_, _) => throw new InvalidOperationException("read")),
            TestRequired.Absent<ICharacterIdentityQueryDomainService>(), NullLogger<FriendDepartureParticipant>.Instance);

        Assert.Null(await friends.CaptureAsync(new(Leaver, true), CancellationToken.None));
    }
}
