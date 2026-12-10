using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Protocol.Game.GuildDungeon;
using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Abstractions.World.BossTower;
using System.Diagnostics.CodeAnalysis;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Accounts;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Characters;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Application.Sessions;
using Dfo.Server.Application.Sessions.Lifecycle;
using Dfo.Server.Application.Tests.Sessions.Lifecycle;
using Dfo.Server.Application.Tests.Characters;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Application.Users;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.OnlineUsers;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.SelectCharacter;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Dfo.Server.Protocol.Game.Login;
using Dfo.Server.Protocol.Game.Party;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Protocol.Game.TownProjection;
using Dfo.Server.Protocol.Game;
using Microsoft.Extensions.Logging.Abstractions;
using Dfo.Server.Testing;

namespace Dfo.Server.Application.Tests.Game;

public sealed partial class SelectCharacterLifecycleTests
{
    [Fact]
    public async Task Tau_current_period_is_rechecked_after_publication_even_when_scheduled_snapshot_missed_selection()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var f = await Fixture.CreateAsync(tau: new TauMarker());
            await f.Handler.HandleAsync(f.Context, f.Command, default);
            var types = f.Bus.DispatchedCommands;
            Assert.True(types.IndexOf(typeof(RefillTauStage))
                > types.IndexOf(typeof(PublishSelectedCharacterSessionStage)));
            Assert.True(types.IndexOf(typeof(RefillTauStage))
                < types.IndexOf(typeof(SynchronizeSelectedCharacterQuestsStage)));
        });
    }
    private static readonly UsageQuotaFamily[] SelectionQuotaOrder =
    [UsageQuotaFamily.DimensionDungeon, UsageQuotaFamily.MirrorDungeon, UsageQuotaFamily.DespairTower,
        UsageQuotaFamily.AltarDungeon, UsageQuotaFamily.TournamentDungeon, UsageQuotaFamily.HerasDungeon,
        UsageQuotaFamily.LostLand, UsageQuotaFamily.GoldSilverHorn];
    private static IEnumerable<string> SupplementalStages =>
        new[] { "weakness", "premium" }.Concat(SelectionQuotaOrder.Select(family => $"quota:{family}"))
            .Append("guild-dungeon");

    private static string[] WithSupplementalStages(string[] lifecycle) =>
        lifecycle.SelectMany(stage => stage == "premium"
            ? SupplementalStages
            : [stage]).ToArray();
    private static IReadOnlyList<(NotificationAudience Audience, object Notification)> AssertSupplementalDelivery(Fixture fixture)
    {
        // Baseline DI supplies these dependencies; the old nullable fixture omitted their work.
        // Preserve every actual registration, including the exact position between pet and premium.
        var (target, weakness) = Assert.Single(fixture.Sender.Weakness);
        Assert.Equal(fixture.ConnectionId, target);
        Assert.Equal((byte)0, weakness.Value);
        Assert.Equal(SupplementalStages, fixture.Ledger.TakeLast(3 + SelectionQuotaOrder.Length));
        var (recipient, progress) = Assert.Single(fixture.Sender.GuildDungeon);
        Assert.Equal(fixture.ConnectionId, recipient);
        Assert.Null(progress.View);
        Assert.Equal(1, fixture.Ledger.Count(stage => stage == "weakness"));
        var quotaEntries = fixture.Notifications.Published.Where(entry => entry.Notification is UsageQuotaViewChanged).ToArray();
        Assert.Equal(SelectionQuotaOrder, quotaEntries.Select(entry => ((UsageQuotaViewChanged)entry.Notification).Family));
        var selected = fixture.Directory.FindByConnection(fixture.ConnectionId);
        Assert.NotNull(selected);
        Assert.All(quotaEntries, entry =>
        {
            Assert.Equal(selected.CharacterId, ((UsageQuotaViewChanged)entry.Notification).CharacterId);
            Assert.Equal(selected, Assert.Single(Assert.IsType<NotificationAudience.TheseSessions>(entry.Audience).Sessions));
        });
        var other = fixture.Notifications.Published.Where(entry => entry.Notification is not UsageQuotaViewChanged).ToArray();
        Assert.Equal(other.Concat(quotaEntries), fixture.Notifications.Published);
        return other;
    }
    private sealed class TauMarker : ITauKingdomDomainService
    {
        public bool Supports(int dungeonId) => dungeonId == 3700;
        public ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<bool> RefillOnlineTicketAsync(SelectedSessionIdentity session, CancellationToken ct) => ValueTask.FromResult(true);
    }
    [Fact]
    public async Task Success_OrdersRequiredDeliveryBeforePublicationAndPostEntryStages()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var fixture = await Fixture.CreateAsync();

            await fixture.Handler.HandleAsync(
                fixture.Context, fixture.Command, CancellationToken.None);
            var result = fixture.Bus.State!;

            var spawn = fixture.Result.World.Channel.Spawn;
            Assert.Equal(
                new CharacterPositionState(spawn.TownId, spawn.AreaId, spawn.X, spawn.Y, spawn.Direction),
                result.Character.Position);
            Assert.Equal(result.Character.Position, fixture.Mutations.PersistedPosition);
            // The refill runs and its delta goes out before the post-marker frames, not after. That
            // order is on the wire: the reference session's one UPDATE_ITEM_LIST sits directly after
            // USER_POSITION, ahead of the invisibility flags, the clone title, the roster payload and
            // the honour level.
            Assert.Equal(
                WithSupplementalStages(["prepare", "position", "inventory", "static", "message", "message", "pre", "active", "publish",
                    "plan-pvp", "x11", "quest", "pet", "premium"]),
                fixture.Ledger);
            AssertSupplementalDelivery(fixture);
            Assert.Equal(
                [
                    typeof(PrepareSelectedCharacterSessionStage),
                    typeof(CleanupExpiredCharacterItemsStage),
                    typeof(EnsureDailyContractPuppetsStage),
                    typeof(InitializeHousingStage),
                    typeof(PrepareSelectedCharacterStateStage),
                    typeof(ApplySelectedCharacterDailyRefillStage),
                    typeof(PublishSelectedCharacterSessionStage),
                    typeof(SynchronizeSelectedCharacterQuestsStage),
                    typeof(ReviveSelectedCharacterPetStage),
                ],
                fixture.Bus.DispatchedCommands);
            Assert.NotNull(fixture.Directory.Find(fixture.AccountId));
            Assert.Equal(
                result.Character.Identity.CharacterId,
                fixture.Users.GetRequired(fixture.OnlineUserId).CurrentCharacterId);
            Assert.Empty(fixture.Closer.Closed);
        });
    }

    /// <summary>
    /// A refill that committed something puts the bag change on the wire, in its own place.
    /// </summary>
    /// <remarks>
    /// The frame is the one a cleared run's card reward now sends too, and it was moved out of the
    /// state-synchronization slice so that both may send it. This is the entry path's half of that:
    /// it still sends it, still after the refill and still before the post-marker tail. The
    /// fixture's ordinary refill commits nothing, which is why this asks for one that does.
    /// </remarks>
    [Fact]
    public async Task CommittedRefill_SendsTheBagChangeBetweenTheRefillAndTheTail()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var fixture = await Fixture.CreateAsync(refillCommits: true);

            await fixture.Handler.HandleAsync(
                fixture.Context, fixture.Command, CancellationToken.None);

            Assert.Equal(
                WithSupplementalStages(["prepare", "position", "inventory", "static", "message", "message", "delta", "pre", "active", "publish",
                    "plan-pvp", "x11", "quest", "pet", "premium"]),
                fixture.Ledger);
            AssertSupplementalDelivery(fixture);
        });
    }

    [Fact]
    public async Task Selected_character_receives_stored_active_mood_after_the_scene_roster()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var fixture = await Fixture.CreateAsync(mood: 4);

            await fixture.Handler.HandleAsync(fixture.Context, fixture.Command, CancellationToken.None);

            var ownerMessages = fixture.Sender.DirectMessages
                .Where(delivery => delivery.Target == fixture.ConnectionId)
                .Select(delivery => delivery.Message)
                .ToList();
            var sceneRoster = ownerMessages.FindIndex(message => message is AccountRosterStateMessage);
            Assert.True(sceneRoster >= 0);
            var refresh = Assert.Single(ownerMessages.Skip(sceneRoster + 1).OfType<CurrentUserStateMessage>());
            Assert.Equal(fixture.Result.Character.Identity.CharacterId, refresh.Character.Identity.CharacterId);
            Assert.Equal((ushort)4, System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(
                refresh.EncodeBody().AsSpan()[^5..]));
        });
    }

    /// <summary>
    /// D9 (RQ-009 a): a failure after publication departs nothing in the command. The attempt stays in the world until
    /// its connection's disconnect departs it; only that connection is closed.
    /// </summary>
    [Fact]
    public async Task RequiredOwnerFailure_LeavesTheAttemptToTheDisconnectAndClosesOnlyItsConnection()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var fixture = await Fixture.CreateAsync(failTrailingLocks: true);

            await Assert.ThrowsAsync<IOException>(async () =>
                await fixture.Handler.HandleAsync(
                    fixture.Context, fixture.Command, CancellationToken.None));

            Assert.Equal(
                ["prepare", "position", "inventory", "static", "message", "message", "pre", "active", "publish",
                    "plan-pvp", "x11", "close"],
                fixture.Ledger);
            var attempt = Assert.IsType<SelectedSessionIdentity>(fixture.Directory.Find(fixture.AccountId));
            Assert.True(fixture.Directory.IsInWorld(attempt));
            Assert.Equal(attempt.CharacterId, fixture.Users.GetRequired(fixture.OnlineUserId).CurrentCharacterId);
            Assert.Empty(fixture.Cleanup.Calls);
            Assert.Equal([fixture.ConnectionId], fixture.Closer.Closed);
        });
    }

    /// <summary>
    /// The publication step itself failing (D9, RQ-009 a): the session has entered the world and stays so, nothing
    /// after publication runs, nothing is departed here, and only this connection is closed for the disconnect to
    /// depart it.
    /// </summary>
    [Fact]
    public async Task PublicationFailure_LeavesTheSessionInTheWorldForTheDisconnectAndClosesOnlyItsConnection()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var fixture = await Fixture.CreateAsync(failPublication: true);

            await Assert.ThrowsAsync<IOException>(async () =>
                await fixture.Handler.HandleAsync(
                    fixture.Context, fixture.Command, CancellationToken.None));

            Assert.Equal(["prepare", "position", "inventory", "static", "message", "message", "pre", "active", "close"],
                fixture.Ledger);
            var attempt = Assert.IsType<SelectedSessionIdentity>(fixture.Directory.Find(fixture.AccountId));
            Assert.True(fixture.Directory.IsInWorld(attempt));
            Assert.Empty(fixture.Cleanup.Calls);
            Assert.Equal([fixture.ConnectionId], fixture.Closer.Closed);
        });
    }

    /// <summary>
    /// DR-1, the kept workflow branch (TASK-24 R1): the trailing locks cannot be registered for the requester (their
    /// encoding fails at the registration point, where the transitional double threw). The connection is closed after
    /// the entries already registered, as before the outbox; the attempt is not compensated (D9, RQ-009 a) and stays
    /// selected until the disconnect departs it.
    /// </summary>
    [Fact]
    public async Task An_entry_message_that_cannot_be_registered_closes_the_requester_without_compensation()
    {
        await using var outbound = new Dfo.Server.Protocol.Tests.Outbox.XoDelivery();
        var fixture = await Fixture.CreateAsync(
            gameSender: outbound.Game, connectionCloser: outbound.Closer);
        outbound.Connect(fixture.Context.Connection);
        outbound.Encoder.Fail(fixture.ConnectionId,
            message => message.GetType().Name == "TrailingEquipmentLockSnapshotMessage",
            () => new IOException("required delivery failed"));

        await Assert.ThrowsAsync<IOException>(() => outbound.RunAsync(() =>
            fixture.Handler.HandleAsync(fixture.Context, fixture.Command, CancellationToken.None).AsTask()));
        await outbound.SettledAsync();

        Assert.DoesNotContain("cleanup", fixture.Ledger);
        Assert.NotNull(TestGameplay.Run(() => fixture.Directory.Find(fixture.AccountId)));
        Assert.True(outbound.CloseRegistered(fixture.ConnectionId));
        var entries = outbound.Recorder.Entries.ToList();
        Assert.True(entries.FindIndex(entry => !entry.IsClose) < entries.FindIndex(entry => entry.IsClose),
            "the accepted entry registered before the failure goes out before the close");
        Assert.True(await outbound.ClosedAsync(fixture.ConnectionId));
    }

    /// <summary>
    /// DR-1 (TASK-24 T1): the entry is registered whole and the CMD succeeds; its delivery then fails in transport.
    /// The sender closes the connection and nothing is compensated here: the session is torn down by the
    /// connection's own disconnect CMD (TASK-23 W5 and N9 on the wire).
    /// </summary>
    [Fact]
    public async Task An_entry_whose_delivery_fails_in_transport_is_closed_by_the_sender_without_compensation()
    {
        await using var outbound = new Dfo.Server.Protocol.Tests.Outbox.XoDelivery();
        var fixture = await Fixture.CreateAsync(
            gameSender: outbound.Game, connectionCloser: outbound.Closer);
        outbound.Connect(fixture.Context.Connection);
        outbound.Transport.Fail(fixture.ConnectionId);

        await outbound.RunAsync(() =>
            fixture.Handler.HandleAsync(fixture.Context, fixture.Command, CancellationToken.None).AsTask());
        await outbound.SettledAsync();

        Assert.DoesNotContain("cleanup", fixture.Ledger);
        Assert.NotNull(fixture.Directory.Find(fixture.AccountId));
        Assert.DoesNotContain(outbound.Recorder.Entries, entry => entry.IsClose);
        Assert.Contains(outbound.Outcomes(fixture.ConnectionId), outcome => outcome == Dfo.Server.Abstractions.Execution.OutboundOutcome.Failed);
        Assert.True(await outbound.ClosedAsync(fixture.ConnectionId));
    }

    /// <summary>
    /// AC-011, the third wire-level case, at the sender level (TASK-24 ruling 3; on the characterization host the
    /// requester always lands on the non-shared town gate, so no peer could be told without a production change).
    /// A selection fails after its publication. D9 (RQ-009 a): the selection itself tells the peer nothing and only
    /// closes the requester; the departure runs when the requester's connection is gone, and that is when the peer's
    /// cleanup notice reaches the real notice delivery, after the close.
    /// </summary>
    [Fact]
    public async Task A_selection_failing_after_publication_leaves_the_peers_cleanup_notice_to_the_disconnect()
    {
        await using var outbound = new Dfo.Server.Protocol.Tests.Outbox.XoDelivery();
        var peer = SelectedSessionIdentity.Create(
            new AccountId(777), new CharacterId(4243), new NetworkConnectionId("Game:peer"), 1, 10011);
        var departureDelivery = SessionDepartureComposition.Delivery(outbound.Ordering,
            outbound.Game, outbound.Projections, new PartyProjectionStreamRegistry());
        var fixture = await Fixture.CreateAsync(failQuest: true,
            gameSender: outbound.Game, connectionCloser: outbound.Closer, departureDelivery: departureDelivery);
        fixture.Cleanup.Notices = session =>
            [new TownPeerDepartureNotice([peer], new SelectedSessionCleanupNotice(SelectedSessionCleanupNoticeKind.TownDeparture, session.WireUserId))];
        outbound.Connect(fixture.Context.Connection);
        outbound.Connect(peer.ConnectionId);

        await Assert.ThrowsAsync<IOException>(() => outbound.RunAsync(() =>
            fixture.Handler.HandleAsync(fixture.Context, fixture.Command, CancellationToken.None).AsTask()));
        await outbound.SettledAsync();

        Assert.DoesNotContain("cleanup", fixture.Ledger);
        Assert.Equal(-1, PeerNotice(outbound.Recorder.Entries.ToList(), peer));
        Assert.True(outbound.CloseRegistered(fixture.ConnectionId));
        Assert.True(await outbound.ClosedAsync(fixture.ConnectionId));

        // The requester's transport has closed: its disconnect departs what the selection left in the world.
        var observer = new OnlineUserConnectionObserver(fixture.Users, fixture.Directory, fixture.Cleanup,
            new StubChannelEntryPolicy(), new StubServerConfigService(), new LifecycleTestOutbox(outbound.Game),
            TimeProvider.System, clientSettings: ProtocolAlgorithmFixture.Decorate(ProtocolAlgorithmFixture.Default<IClientSettingsDomainService>(),
                (method, args) => method.Name == nameof(IClientSettingsDomainService.ForgetConnection) ? (true, null) : (false, null)));
        await outbound.RunAsync(() => observer.DisconnectedAsync(fixture.Context.Connection, CancellationToken.None).AsTask());
        await outbound.SettledAsync();

        var (departed, notifyOwner) = Assert.Single(fixture.Cleanup.Calls);
        Assert.Equal(fixture.ConnectionId, departed.ConnectionId);
        Assert.False(notifyOwner);
        var entries = outbound.Recorder.Entries.ToList();
        var notice = PeerNotice(entries, peer);
        var close = entries.FindIndex(entry => entry.IsClose && entry.Connection.ConnectionId == fixture.ConnectionId);
        Assert.True(notice >= 0, "the peer's cleanup notice was registered");
        Assert.True(notice > close, "the peer is told by the disconnect, after the requester was closed");
        Assert.Equal(Dfo.Server.Abstractions.Execution.OutboundOutcome.Delivered, outbound.Observer.OutcomeOf(entries[notice]));
        Assert.False(outbound.Transport.IsClosed(peer.ConnectionId));
    }

    private static int PeerNotice(List<Dfo.Server.Abstractions.Execution.OutboundEntry> entries, SelectedSessionIdentity peer) =>
        entries.FindIndex(entry => entry.Connection.ConnectionId == peer.ConnectionId
            && entry.Messages.Any(message => message is Dfo.Server.Protocol.Tests.Outbox.XoProjected { Notification: "SessionCleanupAnnounced" }));

    /// <summary>
    /// D9: the batch is registered once the one pre-publication transaction committed, so a batch frame that cannot
    /// be registered fails the selection after the refill committed; the refill is not taken back, and the selected
    /// attempt is not departed by the selection (RQ-009 a). The next selection on the same connection departs it as a
    /// switch and refills again under its own per-period claim.
    /// </summary>
    [Fact]
    public async Task StaticRegistrationFailure_FailsTheSelectionAfterTheRefillCommitted()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var fixture = await Fixture.CreateAsync(failStatic: true);

            await Assert.ThrowsAsync<IOException>(async () =>
                await fixture.Handler.HandleAsync(fixture.Context, fixture.Command, CancellationToken.None));

            Assert.Equal(["prepare", "position", "inventory", "static", "close"], fixture.Ledger);
            Assert.NotNull(fixture.Directory.Find(fixture.AccountId));
            Assert.Equal(1, fixture.Inventory.Claims);

            fixture.Sender.FailStatic = false;
            await fixture.Handler.HandleAsync(
                fixture.Context,
                fixture.Command,
                CancellationToken.None);
            Assert.Equal(2, fixture.Inventory.Claims);
        });
    }

    /// <summary>
    /// The refusal pair, then the close; D9 (RQ-009 a): the selected attempt is no longer departed and released by
    /// the selection, the disconnect the close causes does that.
    /// </summary>
    [Fact]
    public async Task ExpiredItemCleanupRefusal_RejectsBeforeCharacterSnapshotAndCloses()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var fixture = await Fixture.CreateAsync(refuseExpiredCleanup: true);

            await Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await fixture.Handler.HandleAsync(fixture.Context, fixture.Command, CancellationToken.None));

            Assert.Equal(["prepare", "x08", "close"], fixture.Ledger);
            Assert.Equal(0, fixture.Sender.StateMessageCount);
            Assert.Equal(0, fixture.Inventory.Claims);
            Assert.False(fixture.Directory.IsInWorld(Assert.IsType<SelectedSessionIdentity>(fixture.Directory.Find(fixture.AccountId))));
            Assert.DoesNotContain(typeof(PrepareSelectedCharacterStateStage), fixture.Bus.DispatchedCommands);
        });
    }

    /// <summary>As the refusal above (D9, RQ-009 a): the pair, the close, and the attempt left to the disconnect.</summary>
    [Fact]
    public async Task ExpiredItemCleanupException_RejectsBeforeCharacterSnapshotAndCloses()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var fixture = await Fixture.CreateAsync(failExpiredCleanup: true);

            var error = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await fixture.Handler.HandleAsync(fixture.Context, fixture.Command, CancellationToken.None));

            Assert.IsType<IOException>(error.InnerException);
            Assert.Equal(["prepare", "x08", "close"], fixture.Ledger);
            Assert.Equal(0, fixture.Sender.StateMessageCount);
            Assert.False(fixture.Directory.IsInWorld(Assert.IsType<SelectedSessionIdentity>(fixture.Directory.Find(fixture.AccountId))));
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MissingRequiredPrePublicationState_EmitsNoAcceptedOutput(
        bool missingRoster)
    {
        await TestGameplay.RunAsync(async () =>
        {
            var fixture = await Fixture.CreateAsync(
                missingRoster: missingRoster,
                missingSkillMirror: !missingRoster);

            await Assert.ThrowsAsync<InvalidDataException>(async () =>
                await fixture.Handler.HandleAsync(
                    fixture.Context, fixture.Command, CancellationToken.None));

            Assert.Equal(0, fixture.Sender.StateMessageCount);
            Assert.DoesNotContain("pre", fixture.Ledger);
            // D9 (RQ-009 a): closed, not compensated.
            Assert.Equal(["prepare", "position", "close"], fixture.Ledger);
        });
    }

    [Fact]
    public async Task QuestAndPetChangesRemainInDeliveryWithoutReplacingASessionSnapshot()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var fixture = await Fixture.CreateAsync(changeQuest: true, revivePet: true);

            await fixture.Handler.HandleAsync(
                fixture.Context, fixture.Command, CancellationToken.None);
            var result = fixture.Bus.State!;

            Assert.Equal(3, Assert.Single(result.CharacterEntry.Quests.ActiveQuests).TriggerValue);
            Assert.Equal(1, Assert.Single(result.CharacterEntry.Features.Pets).Field04);
            Assert.NotNull(fixture.SessionEntry.RuntimeResult);
            Assert.DoesNotContain("runtime-update", fixture.Ledger);
        });
    }

    [Fact]
    public async Task RejectedRepeatedLoginStillLetsDisconnectObserverCleanupTheSelectedSession()
    {
        var fixture = await Fixture.CreateAsync();
        await TestGameplay.RunAsync(async () =>
        {
            await fixture.Handler.HandleAsync(
                fixture.Context, fixture.Command, CancellationToken.None);
        });
        var selected = TestGameplay.Run(() =>
        {
            var selected = Assert.IsType<SelectedSessionIdentity>(
                fixture.Directory.FindByConnection(fixture.ConnectionId));
            return selected;
        });
        var sendsBeforeRejection = fixture.Sender.StateMessageCount;
        await TestGameplay.RunAsync(async () =>
        {
            var login = GameLoginTests.CreateHandler(
                fixture.Users,
                fixture.Sender,
                new RejectedLoginAuthentication(),
                new UnusedAccountEntryStateDomainService(),
                fixture.Closer,
                NullLogger<GameLoginCommandHandler>.Instance);

            await login.HandleAsync(
                fixture.Context,
                new GameLoginRequest(
                    GameMessageMetadata.Empty,
                    "lifecycle",
                    "already-consumed-ticket-cannot-be-replayed-0"),
                CancellationToken.None);
        });

        TestGameplay.Run(() =>
        {
            Assert.False(fixture.Users.TryGetByConnection(fixture.ConnectionId, out _));
            Assert.Equal(selected, fixture.Directory.FindByConnection(fixture.ConnectionId));
            Assert.Equal(sendsBeforeRejection, fixture.Sender.StateMessageCount);
            Assert.Contains(fixture.ConnectionId, fixture.Closer.Closed);
        });

        var observer = new OnlineUserConnectionObserver(
            fixture.Users,            fixture.Directory,            fixture.Cleanup,            new StubChannelEntryPolicy(),            new StubServerConfigService(),            new LifecycleTestOutbox(fixture.Sender),            TimeProvider.System,clientSettings: ProtocolAlgorithmFixture.Decorate(ProtocolAlgorithmFixture.Default<IClientSettingsDomainService>(),
                (method, args) => method.Name == nameof(IClientSettingsDomainService.ForgetConnection) ? (true, null) : (false, null)));
        await TestGameplay.RunAsync(async () =>
        {
        await observer.DisconnectedAsync(
            fixture.Context.Connection,
            CancellationToken.None);
        });

        TestGameplay.Run(() =>
        {
            var cleanup = Assert.Single(fixture.Cleanup.Calls);
            Assert.Equal(selected, cleanup.Session);
            Assert.False(cleanup.NotifyOwner);
            Assert.Null(fixture.Directory.FindByConnection(fixture.ConnectionId));
            Assert.Null(fixture.Directory.Find(fixture.AccountId));
        });
    }

    [Fact]
    public async Task AdmissionRefusal_SendsOrderedX08AndHasZeroLifecycleSideEffects()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var fixture = await Fixture.CreateAsync(refuseAdmission: true);

            await Assert.ThrowsAsync<Dfo.Server.Data.Channel.ChannelAdmissionRefusedException>(async () =>
                await fixture.Handler.HandleAsync(
                    fixture.Context, fixture.Command, CancellationToken.None));

            Assert.Equal(["prepare", "x08"], fixture.Ledger);
            Assert.Null(fixture.Directory.Find(fixture.AccountId));
            Assert.Null(fixture.Users.GetRequired(fixture.OnlineUserId).CurrentCharacterId);
            Assert.Empty(fixture.Closer.Closed);
        });
    }

    [Fact]
    public async Task AdmissionRefusal_DoesNotSaveOrReleaseExistingDirtyLease()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var fixture = await Fixture.CreateAsync(refuseAdmission: true);
            var previous = SelectedSessionIdentity.Create(
                fixture.AccountId, fixture.Result.Character.Identity.CharacterId,
                fixture.ConnectionId, fixture.AuthenticatedGeneration,
                StubChannelEntryPolicy.GeneralChannel.ListenerPort);
            fixture.Directory.Select(previous);

            await Assert.ThrowsAsync<Dfo.Server.Data.Channel.ChannelAdmissionRefusedException>(async () =>
                await fixture.Handler.HandleAsync(fixture.Context, fixture.Command, CancellationToken.None));

            Assert.Equal(0, fixture.Inventory.Saves);
            Assert.Equal(previous, fixture.Directory.Find(fixture.AccountId));
            Assert.Empty(fixture.Cleanup.Calls);
        });
    }

    [Fact]
    public async Task UnrepresentableWireIdentity_HasZeroRegisteredOrDurablePreparationSideEffects()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var fixture = await Fixture.CreateAsync(invalidWireIdentity: true);

            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
                await fixture.Handler.HandleAsync(fixture.Context, fixture.Command, CancellationToken.None));

            Assert.Equal(0, fixture.Preparation!.FullPreparationCalls);
            Assert.Equal(["prepare"], fixture.Ledger);
            Assert.Null(fixture.Directory.Find(fixture.AccountId));
            Assert.Empty(fixture.Cleanup.Calls);
            Assert.Empty(fixture.Closer.Closed);
        });
    }

    /// <summary>D9 (RQ-009 a): the selected attempt is closed, not departed or released by the selection.</summary>
    [Fact]
    public async Task FullPreparationFailure_AfterRegistrationClosesWithoutCompensating()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var fixture = await Fixture.CreateAsync(failPreparation: true);

            await Assert.ThrowsAsync<IOException>(async () =>
                await fixture.Handler.HandleAsync(fixture.Context, fixture.Command, CancellationToken.None));

            Assert.Equal(1, fixture.Preparation!.FullPreparationCalls);
            Assert.Equal(["prepare", "close"], fixture.Ledger);
            Assert.NotNull(fixture.Directory.Find(fixture.AccountId));
            Assert.Equal([fixture.ConnectionId], fixture.Closer.Closed);
        });
    }

    /// <summary>
    /// D9 (RQ-009 a): the published attempt is not departed by the selection; it stays in the world, not ready, until
    /// its connection's disconnect departs it.
    /// </summary>
    [Fact]
    public async Task PvpDirectFailure_DoesNotMarkReadyAndLeavesThePublishedAttemptToTheDisconnect()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var fixture = await Fixture.CreateAsync(planPvp: true, failPvp: true);

            await Assert.ThrowsAsync<IOException>(async () =>
                await fixture.Handler.HandleAsync(
                    fixture.Context, fixture.Command, CancellationToken.None));

            Assert.Equal(
                ["prepare", "position", "inventory", "static", "message", "message", "pre", "active", "publish",
                    "plan-pvp", "pvp", "close"],
                fixture.Ledger);
            Assert.DoesNotContain("ready", fixture.Ledger);
            var attempt = Assert.IsType<SelectedSessionIdentity>(fixture.Directory.Find(fixture.AccountId));
            Assert.True(fixture.Directory.IsInWorld(attempt));
            Assert.Equal(attempt.CharacterId, fixture.Users.GetRequired(fixture.OnlineUserId).CurrentCharacterId);
        });
    }

    [Fact]
    public async Task Pvp_plan_publishes_the_newcomer_to_its_audience_and_the_selection_completes_every_stage()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var fixture = await Fixture.CreateAsync(planPvp: true, failPvpTarget: true);

            await fixture.Handler.HandleAsync(
                fixture.Context, fixture.Command, CancellationToken.None);

            Assert.Equal(
                WithSupplementalStages(["prepare", "position", "inventory", "static", "message", "message", "pre", "active", "publish",
                    "plan-pvp", "pvp", "ready", "target", "x11", "quest", "pet", "premium"]),
                fixture.Ledger);
            AssertSupplementalDelivery(fixture);
            Assert.NotNull(fixture.Directory.Find(fixture.AccountId));
            Assert.Empty(fixture.Closer.Closed);

            // Who was told, and what about. The fan-out used to be a list of connections built by the
            // domain service; it is the same people and the same subject, said in characters.
            var (audience, notification) = Assert.Single(AssertSupplementalDelivery(fixture));
            Assert.Equal(
                [new CharacterId(4242)],
                Assert.IsType<NotificationAudience.TheseCharacters>(audience).CharacterIds);
            // Built from the state that was published, not from the one this fixture started with:
            // spawn placement moves the character between the two, and asserting against the earlier
            // value is how a first attempt at this case managed to fail while the code was right.
            Assert.Equal(
                fixture.SessionEntry.RuntimeResult!.Character,
                Assert.IsType<PvpParticipantPublished>(notification).Newcomer.Character);
        });
    }

    [Fact]
    public async Task EnteringAnOccupiedTown_PublishesTheNewcomerToTheExistingCharacters()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var fixture = await Fixture.CreateAsync(planTown: true);

            await fixture.Handler.HandleAsync(
                fixture.Context, fixture.Command, CancellationToken.None);

            var (audience, notification) = Assert.Single(AssertSupplementalDelivery(fixture));
            Assert.Equal(
                [new CharacterId(4243)],
                Assert.IsType<NotificationAudience.TheseSessions>(audience).Sessions
                    .Select(value => value.CharacterId));
            Assert.Equal("TownParticipantPublished", notification.GetType().Name);

            var partySteps = fixture.Ledger
                .Where(value => value.StartsWith("party:", StringComparison.Ordinal))
                .ToArray();
            Assert.Equal(["party:501", "party:4243"], partySteps);
            var firstParty = fixture.Ledger.IndexOf(partySteps[0]);
            Assert.Equal("pre", fixture.Ledger[firstParty - 1]);
            Assert.Equal("target", fixture.Ledger[firstParty + 1]);
            Assert.Equal(partySteps[1], fixture.Ledger[firstParty + 2]);
        });
    }

    [Fact]
    public async Task TransientTownPublicationFailureRetriesBeforeSendingPartyState()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var fixture = await Fixture.CreateAsync(
                planTown: true,
                failFirstTownPublication: true);

            await fixture.Handler.HandleAsync(
                fixture.Context, fixture.Command, CancellationToken.None);

            Assert.Equal(
                ["party:501", "party:4243"],
                fixture.Ledger
                    .Where(value => value.StartsWith("party:", StringComparison.Ordinal)));
            Assert.Equal(2, AssertSupplementalDelivery(fixture).Count);
        });
    }

    [Fact]
    public async Task A_selection_that_replaces_an_older_session_tells_the_members_left_in_its_conversations()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var fixture = await Fixture.CreateAsync();
            Assert.True(fixture.Users.TryGetByConnection(fixture.ConnectionId, out var before));
            var old = SelectedSessionIdentity.Create(
                fixture.AccountId, new CharacterId(500), fixture.ConnectionId,
                before!.Generation, StubChannelEntryPolicy.GeneralChannel.ListenerPort);
            fixture.Directory.Select(old);
            fixture.Active.EnterWorld(old);
            var remaining = SelectedSessionIdentity.Create(
                new AccountId(777), new CharacterId(4243), new NetworkConnectionId("Game:peer"), 1, 10011);
            var departure = new Dfo.Server.Data.Chat.ChatConversationDeparture(new(9),
                new(old, "old"u8.ToArray()), new(remaining, "peer"u8.ToArray()));
            fixture.Cleanup.Notices = _ => [new Dfo.Server.Abstractions.Chat.ConversationDepartureNotice([departure])];

            await fixture.Handler.HandleAsync(
                fixture.Context, fixture.Command, CancellationToken.None);

            var (audience, notification) = Assert.Single(fixture.Notifications.Published,
                entry => entry.Notification is Dfo.Server.Protocol.Game.ChatConversationLeft);
            Assert.Equal([remaining], Assert.IsType<NotificationAudience.TheseSessions>(audience).Sessions);
            Assert.Same(departure, ((Dfo.Server.Protocol.Game.ChatConversationLeft)notification).Departure);
        });
    }

    [Fact]
    public async Task SameConnectionSwitch_RefreshesGenerationAfterNormalCleanup()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var fixture = await Fixture.CreateAsync();
            Assert.True(fixture.Users.TryGetByConnection(fixture.ConnectionId, out var before));
            var old = SelectedSessionIdentity.Create(
                fixture.AccountId, new CharacterId(500), fixture.ConnectionId,
                before!.Generation, StubChannelEntryPolicy.GeneralChannel.ListenerPort);
            fixture.Directory.Select(old);
            fixture.Active.EnterWorld(old);
            fixture.Ledger.Clear();
            Assert.True(fixture.Users.TryGetByConnection(fixture.ConnectionId, out var selected));

            await fixture.Handler.HandleAsync(
                fixture.Context, fixture.Command, CancellationToken.None);

            var current = fixture.Directory.Find(fixture.AccountId)!;
            Assert.True(current.ConnectionGeneration > selected!.Generation);
            Assert.Equal([(old, true)], fixture.Cleanup.Calls);
            Assert.DoesNotContain(fixture.ConnectionId, fixture.Closer.Closed);
            Assert.False(fixture.Directory.ReleaseExact(old));
        });
    }

    [Fact]
    public async Task CrossConnectionDisplacement_CleansCurrentOwnerBeforeRegisteringReplacement()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var fixture = await Fixture.CreateAsync();
            var displaced = SelectedSessionIdentity.Create(
                fixture.AccountId, new CharacterId(500), new NetworkConnectionId("Game:old"),
                1, StubChannelEntryPolicy.GeneralChannel.ListenerPort);
            fixture.Directory.Select(displaced);

            await fixture.Handler.HandleAsync(fixture.Context, fixture.Command, CancellationToken.None)
                .AsTask().WaitAsync(TimeSpan.FromSeconds(2));

            Assert.Equal([(displaced, false)], fixture.Cleanup.Calls);
            Assert.Equal([displaced], fixture.Cleanup.SelectedOwnersAtCall);
            Assert.Contains(displaced.ConnectionId, fixture.Closer.Closed);
            Assert.Equal(fixture.ConnectionId, fixture.Directory.Find(fixture.AccountId)!.ConnectionId);
        });
    }

    [Fact]
    public async Task DisplacedCleanupFailure_RemovesNewAttemptAndClosesCurrentConnection()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var fixture = await Fixture.CreateAsync();
            var displaced = SelectedSessionIdentity.Create(
                fixture.AccountId, new CharacterId(500), new NetworkConnectionId("Game:old-fault"),
                1, StubChannelEntryPolicy.GeneralChannel.ListenerPort);
            fixture.Directory.Select(displaced);
            fixture.Cleanup.FailureSession = displaced;

            await Assert.ThrowsAsync<IOException>(async () =>
                await fixture.Handler.HandleAsync(fixture.Context, fixture.Command, CancellationToken.None));

            Assert.Null(fixture.Directory.Find(fixture.AccountId));
            Assert.Contains(fixture.ConnectionId, fixture.Closer.Closed);
            Assert.Contains(displaced.ConnectionId, fixture.Closer.Closed);
        });
    }

    private sealed class Fixture
    {
        private Fixture(
            AccountId accountId,
            NetworkConnectionId connectionId,
            SelectCharacterResult result,
            List<string> ledger,
            ISelectedSessionDomainService directory,
            RecordingActive active,
            RecordingCloser closer,
            UserDomainServices users,
            RecordingDeparture cleanup,
            CharacterMutations mutations,
            InventoryPreparation inventory,
            RecordingSender sender,
            RecordingNotifications notifications,
            SessionEntry sessionEntry,
            Preparation? preparation,
            RecordingCommandBus bus,
            SelectCharacterHandler handler,
            SelectCharacterRequest command,
            OnlineUserId onlineUserId,
            long authenticatedGeneration)
        {
            AccountId = accountId;
            ConnectionId = connectionId;
            Result = result;
            Ledger = ledger;
            Directory = directory;
            Active = active;
            Closer = closer;
            Users = users;
            Cleanup = cleanup;
            Mutations = mutations;
            Inventory = inventory;
            Sender = sender;
            Notifications = notifications;
            SessionEntry = sessionEntry;
            Preparation = preparation;
            Bus = bus;
            Handler = handler;
            Command = command;
            OnlineUserId = onlineUserId;
            AuthenticatedGeneration = authenticatedGeneration;
            Context = new NetworkDispatchContext(new NetworkConnectionContext(
                connectionId,
                NetworkEndpointKind.Game,
                StubChannelEntryPolicy.GeneralChannel.ListenerPort));
        }

        public AccountId AccountId { get; }
        public NetworkConnectionId ConnectionId { get; }
        public SelectCharacterResult Result { get; }
        public List<string> Ledger { get; }
        public ISelectedSessionDomainService Directory { get; }
        public RecordingActive Active { get; }
        public RecordingCloser Closer { get; }
        public UserDomainServices Users { get; }
        public RecordingDeparture Cleanup { get; }
        public CharacterMutations Mutations { get; }
        public InventoryPreparation Inventory { get; }
        public RecordingSender Sender { get; }
        public RecordingNotifications Notifications { get; }
        public SessionEntry SessionEntry { get; }
        public Preparation? Preparation { get; }
        public RecordingCommandBus Bus { get; }
        public SelectCharacterHandler Handler { get; }
        public SelectCharacterRequest Command { get; }


        /// <summary>
        /// The connected user this fixture logs in. Which character an account is playing is read
        /// back from this user's own snapshot, which is where publication binds it.
        /// </summary>
        public OnlineUserId OnlineUserId { get; }

        public long AuthenticatedGeneration { get; }
        public NetworkDispatchContext Context { get; }

        public static async ValueTask<Fixture> CreateAsync(
            bool failTrailingLocks = false,
            bool refuseAdmission = false,
            bool planPvp = false,
            bool failPvp = false,
            bool failPvpTarget = false,
            bool failStatic = false,
            bool changeQuest = false,
            bool revivePet = false,
            bool blockStatic = false,
            bool invalidWireIdentity = false,
            bool failPreparation = false,
            bool missingRoster = false,
            bool missingSkillMirror = false,
            bool refillCommits = false,
            bool planTown = false,
            bool failFirstTownPublication = false,
            bool refuseExpiredCleanup = false,
            bool failExpiredCleanup = false,
            ITauKingdomDomainService? tau = null,
            IGameMessageSender? gameSender = null,
            INetworkConnectionCloser? connectionCloser = null,
            bool failQuest = false,
            ISessionDepartureNoticeDelivery? departureDelivery = null,
            IDarkElfRuinsDomainService? ruins = null,
            Dfo.Server.Abstractions.Relations.ICharacterRelationQueryDomainService? relations = null,
            ICharacterIdentityQueryDomainService? identities = null,
            IReadOnlyList<OnlineTicketRefillRegistration>? ticketRefills = null,
            int mood = 0,
            bool failPublication = false)
        {
            return await TestGameplay.RunAsync(async () =>
            {
                var accountId = new AccountId(501);
                var connectionId = new NetworkConnectionId("Game:lifecycle");
                var result = await CharacterEntryInventoryTests.CreateLifecycleResultAsync(accountId, 501, 3);
                if (mood != 0)
                {
                    var publicState = result.CharacterEntry.Public;
                    result = result with
                    {
                        CharacterEntry = result.CharacterEntry with
                        {
                            Public = publicState with
                            {
                                Condition = publicState.Condition with { MoodValue = mood },
                                Identity = new CharacterPublicIdentityEntryState(0, 0, 0),
                            },
                        },
                    };
                }
                if (invalidWireIdentity)
                    result = result with
                    {
                        Character = result.Character with
                        {
                            Identity = result.Character.Identity with
                            { CharacterId = new CharacterId(ushort.MaxValue + 1) }
                        }
                    };
                if (missingRoster)
                    result = result with { RosterEntry = null };
                if (missingSkillMirror)
                    result = result with
                    {
                        CharacterEntry = result.CharacterEntry with
                        {
                            Skills = result.CharacterEntry.Skills with { ProtocolMirror = null },
                        },
                    };
                if (planTown)
                    result = result with
                    {
                        Session = result.Session with
                        {
                            Adjacent = result.Session.Adjacent with
                            {
                                TownPresence = new TownPresenceEntryState(
                                    result.World.Channel.Spawn.TownId,
                                    result.World.Channel.Spawn.AreaId,
                                    [new PresentCharacterState(
                                        new CharacterId(4243),
                                        result.World.Channel.Spawn.TownId,
                                        result.World.Channel.Spawn.AreaId)]),
                            },
                        },
                    };
                var ledger = new List<string>();
                var users = new UserDomainServices(accountId);
                var registered = users.RegisterConnection(new NetworkConnectionContext(
                    connectionId, NetworkEndpointKind.Game, StubChannelEntryPolicy.GeneralChannel.ListenerPort));
                await users.AuthenticateForTestAsync(registered.OnlineUserId);
                var authenticated = users.GetRequired(registered.OnlineUserId);
                var directory = users.Sessions;
                var active = new RecordingActive(directory, ledger);
                var closer = new RecordingCloser(ledger);
                var cleanup = new RecordingDeparture(directory, ledger);
                var mutations = new CharacterMutations(ledger);
                var inventory = new InventoryPreparation(result, ledger, refillCommits);
                var sender = new RecordingSender(
                    ledger, failTrailingLocks, failPvp, failPvpTarget, failStatic, blockStatic);
                var sessionEntry = new SessionEntry(ledger, planPvp, failPublication);
                var notifications = new RecordingNotifications(ledger, failFirstTownPublication);
                var questEntry = new QuestEntry(ledger, changeQuest, failQuest);
                var petEntry = new PetEntry(ledger, revivePet);
                var partyProjection = new RecordingPartyTownProjectionDelivery(ledger);
                var townAreaProjection = global::Dfo.Server.Testing.ProtocolAlgorithmFixture.Create<global::Dfo.Server.Protocol.Game.TownProjection.TownAreaProjectionDelivery>(new SessionPresenceDomainService(), directory, new EmptyCurrentViews(), notifications, partyProjection, gameSender ?? sender, new EveryTownMovement());
                var preparation = refuseAdmission
                    ? null
                    : new Preparation(result, ledger, failPreparation);
                var bus = new RecordingCommandBus(
                    refuseAdmission ? new RefusingPreparation(ledger) : preparation!,
                    new StubExpiredCleanup(refuseExpiredCleanup, failExpiredCleanup),
                    inventory, active, sessionEntry, questEntry, petEntry, cleanup);
                // The quest and pet participants replace the entry snapshot themselves; what they replaced it with is
                // observed where it is handed over, as a unit's result was observed before.
                questEntry.Observed = bus.Observe;
                petEntry.Observed = bus.Observe;
                var stateMessages = new StubEntryBody();
                // The departure's notices go out the way the selection's own frames do, unless a case wires them elsewhere.
                cleanup.Delivery = departureDelivery ?? SessionDepartureComposition.Delivery(
                    ProtocolAlgorithmFixture.Default<IOutboundOrdering>(), new TestGameOutbox(gameSender ?? sender),
                    new TestProjections(notifications), new PartyProjectionStreamRegistry());
                bus.Workflow = new LifecycleWorkflow(users, new TestEntryChannel(), stateMessages, new Spawn(mutations), directory,
                    gameSender ?? sender, notifications, connectionCloser ?? closer, bus,
                    townAreaProjection, tau, ledger, ruins, relations, identities, ticketRefills);
                var handler = new SelectCharacterHandler(bus);
                var command = new SelectCharacterRequest(GameMessageMetadata.Empty, 3);
                return new Fixture(
                    accountId, connectionId, result, ledger, directory, active, closer,
                    users, cleanup, mutations, inventory, sender, notifications, sessionEntry,
                    preparation, bus, handler, command,
                    registered.OnlineUserId, authenticated.Generation);
            });
        }
    }

    private sealed class EveryTownMovement : ITownMovementDomainService
    {
        public ValueTask<bool> DeclaresAreaAsync(
            int townId, int areaId, CancellationToken cancellationToken) =>
            ValueTask.FromResult(true);

        public ValueTask<bool> SharesTownPresenceAsync(
            int townId, int areaId, CancellationToken cancellationToken) =>
            ValueTask.FromResult(true);

        public ValueTask<bool> CanEnterTownAsync(
            ChannelEntryIdentity channel, int townId, CancellationToken cancellationToken) =>
            ValueTask.FromResult(true);
    }

    /// <summary>The services the whole command is built from, and what it was observed doing.</summary>
    /// <remarks>
    /// The dependencies keep the order the fixture always resolved them in: a later supply of the same type wins.
    /// </remarks>
    private sealed class RecordingCommandBus(
        ISelectCharacterPreparationDomainService preparation,
        IExpiredCharacterItemCleanupDomainService expiredItems,
        ISelectCharacterEntryInventoryDomainService inventory,
        ISelectedSessionDomainService sessions,
        ISelectCharacterSessionEntryDomainService sessionEntry,
        ISelectCharacterQuestEntryDomainService quests,
        ISelectCharacterPetEntryDomainService pets,
        ICommandSessionDeparture departure) : ICommandBus
    {
        public ValueTask<TInternal> SendInternalAsync<TInternal>(ICommand<TInternal> command, InternalCommandOrigin origin, CancellationToken ct = default) where TInternal : notnull =>
            ValueTask.FromException<TInternal>(new NotSupportedException("This protocol-only test double does not accept internal commands."));

        public LifecycleWorkflow? Workflow { get; set; }
        public SelectCharacterResult? State { get; private set; }
        public List<Type> DispatchedCommands { get; } = [];

        public async ValueTask<TResult> SendAsync<TResult>(
            ICommand<TResult> command,
            CancellationToken cancellationToken = default)
            where TResult : notnull
        {
            if (command is not GameSelectCharacterCommand whole) throw new NotSupportedException(command.GetType().Name);
            var ctx = DomainCommandFixture.Context(Guid.NewGuid(), typeof(GameSelectCharacterCommand), typeof(LifecycleWorkflow)) with
            { Request = new CommandRequestContext.ProtocolNonEffect(whole.Dispatch,whole.Input,new ProtocolFrameMetadata.Game(whole.Input.Metadata),()=>true) };
            return (TResult)(object)await Workflow!.HandleAsync(ctx, whole, cancellationToken);
        }
        public object[] Dependencies =>
        [
            preparation, expiredItems, inventory, sessions, sessionEntry, quests, pets, departure,
        ];
        public void Observe(object result)
        {
            switch (result)
            {
                case SelectCharacterResult value: State = value; break;
                case EntryInventoryPreparation value: State = value.Result; break;
                case SelectCharacterQuestSynchronization value: State = value.Result; break;
                case SelectCharacterPetRevival value: State = value.Result; break;
            }
        }
    }

    private sealed class TestEntryChannel : Dfo.Server.Abstractions.Channel.IChannelEntryDomainService
    {
        public ValueTask<ChannelEntryIdentity> ResolveAsync(int port, CancellationToken ct) => new StubChannelEntryPolicy().ResolveAsync(port, ct);
        public ValueTask<ChannelAdmissionRefusal?> RefuseAsync(
            ChannelEntryIdentity channel, AccountId accountId, CharacterId characterId, int characterLevel,
            CancellationToken cancellationToken) =>
            new StubChannelEntryPolicy().RefuseAsync(channel, accountId, characterId, characterLevel, cancellationToken);
        public ValueTask<Dfo.Server.Data.Channel.ChannelLoginEntry> ResolveLoginAsync(int port, CancellationToken ct) => throw new NotSupportedException();
    }
    // The real sealed CMD owns every phase. These adapters only observe existing domain and
    // unit boundaries; every work-unit action executes, and unexpected fixture calls fail.
    private sealed class LifecycleWorkflow
    {
        private readonly GameSelectCharacterCommandHandler handler;
        private readonly RecordingCommandBus stages;
        public LifecycleWorkflow(IOnlineUserQueryDomainService users, Dfo.Server.Abstractions.Channel.IChannelEntryDomainService channels,
            Dfo.Server.Protocol.Game.SelectCharacter.Entry.ISessionEntryBody body, ISelectCharacterSpawnDomainService spawn,
            ISelectedSessionDomainService sessions, IGameMessageSender sender,
            IEventService events, INetworkConnectionCloser closer, RecordingCommandBus stages,
            TownAreaProjectionDelivery town, ITauKingdomDomainService? tau,
            List<string> ledger, IDarkElfRuinsDomainService? ruins,
            Dfo.Server.Abstractions.Relations.ICharacterRelationQueryDomainService? relations = null,
            ICharacterIdentityQueryDomainService? identities = null,
            IReadOnlyList<OnlineTicketRefillRegistration>? ticketRefills = null)
        {
            this.stages = stages;
            var dependencies = stages.Dependencies.ToList();
            if (ruins is not null) dependencies.Add(ruins);
            void Stage<T>(string name, Type stage) where T : class
            {
                var actual = dependencies.OfType<T>().First();
                dependencies.RemoveAll(dependency => dependency is T);
                dependencies.Add(ProtocolAlgorithmFixture.Decorate(actual, (method, _) =>
                {
                    if (method.Name == name) stages.DispatchedCommands.Add(stage);
                    return (false, null);
                }));
            }
            // The steps before publication share one unit now; each is still observed where it runs, at its domain call.
            Stage<IExpiredCharacterItemCleanupDomainService>(nameof(IExpiredCharacterItemCleanupDomainService.CleanupAsync),
                typeof(CleanupExpiredCharacterItemsStage));
            Stage<ISelectCharacterPreparationDomainService>(nameof(ISelectCharacterPreparationDomainService.ReadSnapshotAsync),
                typeof(PrepareSelectedCharacterStateStage));
            var inventory = dependencies.OfType<ISelectCharacterEntryInventoryDomainService>().First();
            dependencies.RemoveAll(dependency => dependency is ISelectCharacterEntryInventoryDomainService);
            dependencies.Add(ProtocolAlgorithmFixture.Decorate(inventory, (method, args) =>
            {
                if (method.Name != nameof(ISelectCharacterEntryInventoryDomainService.ApplyDailyRefillAsync)) return (false, null);
                stages.DispatchedCommands.Add(typeof(ApplySelectedCharacterDailyRefillStage));
                // The refill hands its result to the entry; it is observed here, as the refill unit's result was.
                var refill = inventory.ApplyDailyRefillAsync((SelectedSessionIdentity)args[0]!, (SelectCharacterResult)args[1]!,
                    (CancellationToken)args[2]!);
                return (true, Observed(refill));
            }));
            var entry = dependencies.OfType<ISelectCharacterSessionEntryDomainService>().First();
            dependencies.Add(ProtocolAlgorithmFixture.Decorate(entry, (method, args) =>
            {
                if (method.Name == nameof(ISelectCharacterSessionEntryDomainService.Publish))
                    stages.DispatchedCommands.Add(typeof(PublishSelectedCharacterSessionStage));
                if (method.Name == nameof(ISelectCharacterSessionEntryDomainService.PlanPvpPublication))
                    stages.DispatchedCommands.Add(typeof(MarkSelectedCharacterPvpReadyStage));
                return (false, null);
            }));
            var areas = ProtocolAlgorithmFixture.Field<ITownAreaDomainService>(town);
            dependencies.Add(ProtocolAlgorithmFixture.Decorate(areas, (method, args) =>
            {
                if (method.Name == nameof(ITownAreaDomainService.Find) && args[0] is CharacterId character)
                    ledger.Add($"party:{character.Value}");
                return (false, null);
            }));
            var refills = ticketRefills ?? new OnlineTicketRefillRegistration[]
            {
                new("tau-kingdom.ticket-refill.online", 0, "RefillOnlineTauTicket", tau ?? FixtureMethod<ITauKingdomDomainService>(nameof(ITauKingdomDomainService.RefillOnlineTicketAsync), ValueTask.FromResult(false))),
                new("southern-dale.ticket-refill.online", 1, "RefillOnlineSouthernTicket", FixtureMethod<ISouthernDaleDomainService>(nameof(ISouthernDaleDomainService.RefillOnlineTicketAsync), ValueTask.FromResult(false))),
                new("boss-tower.ticket-refill.online", 2, "RefillOnlineBossTowerTicket", FixtureMethod<IBossTowerTicketDomainService>(nameof(IBossTowerTicketDomainService.RefillOnlineTicketAsync), ValueTask.FromResult(false))),
            };
            dependencies.AddRange(SelectionPreparationWrites.Absent());
            dependencies.AddRange(new object[]
            {
                users, channels, body, spawn, new TestGameOutbox(sender), new TestClosures(closer),
                new SelectionUnits(stages, tau is not null, refills.Select(refill => refill.SelectionWorkUnitName).ToHashSet()), new TestProjections(events),
                StageMethod<IQuestHelperPuppetDomainService>(nameof(IQuestHelperPuppetDomainService.EnsureDailyAsync), ValueTask.FromResult(false),
                    typeof(EnsureDailyContractPuppetsStage)),
                StageMethod<IMarriageHousingDomainService>(nameof(IMarriageHousingDomainService.InitializeAsync), ValueTask.CompletedTask,
                    typeof(InitializeHousingStage)),
                refills,
                FixtureMethod<ISeriaDecorationDomainService>(nameof(ISeriaDecorationDomainService.IssueLoginMaterialAsync), ValueTask.CompletedTask),
                FixtureMethod<IClientSettingsDomainService>(nameof(IClientSettingsDomainService.ActivateHotkeyProfile), true),
                FixtureMethod<IItemUsageDomainService>(nameof(IItemUsageDomainService.GetSnapshotAtAsync), ValueTask.FromResult<IReadOnlyList<ItemUsageState>>([])),
                FixtureMethod<IHotDealDomainService>(nameof(IHotDealDomainService.CanUseNativePanel), false),
                // Nobody keeps the selected character, and it keeps nobody, unless a case supplies relations.
                ProtocolAlgorithmFixture.Decorate(ProtocolAlgorithmFixture.Default<Dfo.Server.Abstractions.Relations.ICharacterRelationQueryDomainService>(),
                    (method, args) => method.Name switch
                    {
                        nameof(Dfo.Server.Abstractions.Relations.ICharacterRelationQueryDomainService.ListAsync) =>
                            (true, (object)ValueTask.FromResult<IReadOnlyList<Dfo.Server.Abstractions.Relations.CharacterRelation>>([])),
                        nameof(Dfo.Server.Abstractions.Relations.ICharacterRelationQueryDomainService.ObserversOfAsync) =>
                            (true, (object)ValueTask.FromResult<IReadOnlyList<CharacterId>>([])),
                        _ => (false, null),
                    }),
                SelectCharacterDeliveryOptions.Everything,
            });
            if (relations is not null) dependencies.Add(relations);
            if (identities is not null) dependencies.Add(identities);
            handler = ProtocolAlgorithmFixture.Create<GameSelectCharacterCommandHandler>(dependencies.ToArray());
        }
        public ValueTask<bool> HandleAsync(CommandExecutionContext context, GameSelectCharacterCommand command, CancellationToken ct) =>
            handler.HandleAsync(context, command, ct);
        private static T FixtureMethod<T>(string name, object result) where T : class =>
            ProtocolAlgorithmFixture.Decorate(ProtocolAlgorithmFixture.Default<T>(), (method, args) =>
                method.Name == name ? (true, result) : (false, null));

        /// <summary>The stand-in answering <paramref name="name"/>, which records <paramref name="stage"/> when it is asked.</summary>
        private T StageMethod<T>(string name, object result, Type stage) where T : class =>
            ProtocolAlgorithmFixture.Decorate(ProtocolAlgorithmFixture.Default<T>(), (method, args) =>
            {
                if (method.Name != name) return (false, null);
                stages.DispatchedCommands.Add(stage);
                return (true, result);
            });

        private async ValueTask<EntryInventoryPreparation> Observed(ValueTask<EntryInventoryPreparation> refill)
        {
            var result = await refill;
            stages.Observe(result);
            return result;
        }
    }
    private sealed class SelectionUnits(RecordingCommandBus stages, bool observeTau, IReadOnlySet<string> refillUnits) : ICommandWorkUnits
    {
        private readonly ProtocolAlgorithmFixture.Units actual = new();
        public async ValueTask<T> WriteAsync<T>(CommandExecutionContext context, CommandWorkUnitDeclaration declaration,
            Func<CommandWorkUnit, CancellationToken, ValueTask<T>> action, CancellationToken ct = default) where T : notnull
        {
            Type? stage = declaration.Name switch
            {
                "PrepareSelectedCharacterSession" => typeof(PrepareSelectedCharacterSessionStage),
                // Expired items through the daily refill: one unit, whose steps are observed at their domain calls.
                "PrepareSelectedCharacterEntry" => null,
                "RefillOnlineTauTicket" => observeTau ? typeof(RefillTauStage) : null,
                "RefillOnlineSouthernTicket" or "RefillOnlineBossTowerTicket" or "RecoverDarkElfRuinsRewards" => null,
                "SynchronizeSelectedCharacterQuests" => typeof(SynchronizeSelectedCharacterQuestsStage),
                "ReviveSelectedCharacterPet" => typeof(ReviveSelectedCharacterPetStage),
                _ when refillUnits.Contains(declaration.Name) => null,
                _ => throw new InvalidOperationException($"Unexpected selection unit {declaration.Name}."),
            };
            if (stage is not null) stages.DispatchedCommands.Add(stage);
            try
            {
                var result = await actual.WriteAsync(context, declaration, action, ct);
                stages.Observe(result);
                return result;
            }
            catch (Exception error) { context.Request!.Failed(error); throw; }
        }
        public ValueTask<T> ReadOnlyAsync<T>(CommandExecutionContext context, CommandWorkUnitDeclaration declaration,
            Func<CancellationToken, ValueTask<T>> action, CancellationToken ct = default) where T : notnull
        {
            Assert.Contains(declaration.Name, (string[])["PreflightSelectedCharacterSession"]);
            return actual.ReadOnlyAsync(context, declaration, action, ct);
        }
        public async ValueTask<CommandWriteResult<T>> WriteResultAsync<T>(CommandExecutionContext context, CommandWorkUnitDeclaration declaration,
            Func<CommandWorkUnit, CancellationToken, ValueTask<T>> action, CancellationToken ct = default) where T : notnull
        {
            if (declaration.Name != SessionEntrySlots.SeriaDecorationLogin.UnitName
                && declaration.Name != SessionEntrySlots.PhoenixStarterMail.UnitName
                && declaration.Name != SessionEntrySlots.AdventurerTrainingLogin.UnitName
                && declaration.Name != SessionEntrySlots.FishingLogin.UnitName)
                throw new InvalidOperationException($"Unexpected tolerant selection unit {declaration.Name}.");
            var result = await actual.WriteAsync(context, declaration, action, ct);
            return new CommandWriteResult<T>.Returned(result);
        }
    }
    private sealed class TestGameOutbox(IGameMessageSender sender) : IGameCommandOutbox
    {
        public ValueTask RegisterCmdAsync(NetworkConnectionId id, IGameCmdMessage message, CancellationToken ct) => sender.SendCmdAsync(id,message,ct);
        public ValueTask RegisterNotiAsync(NetworkConnectionId id, IGameNotiMessage message, CancellationToken ct) => sender.SendNotiAsync(id,message,ct);
        public ValueTask RegisterExplicitAsync(NetworkConnectionId id, GameExplicitMessageDelivery delivery, CancellationToken ct) => sender.SendExplicitAsync(id,delivery,ct);
        public ValueTask RegisterBatchAsync(NetworkConnectionContext target, IReadOnlyList<IGameServerMessage> messages, CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class TestProjections(IEventService events) : ICommandProjections
    {
        public ValueTask<NotificationDelivery> ProjectAsync<T>(NotificationAudience audience, T notification, CancellationToken ct=default) where T:class, INotification<T> => events.ProjectAsync(audience,notification,ct);
    }
    private sealed class TestClosures(INetworkConnectionCloser closer) : ICommandConnectionClosures
    {
        public ValueTask ResolveAndRequestCloseAsync(NetworkConnectionId id, CancellationToken ct) => closer.RequestCloseAsync(id,ct);
        public ValueTask RequestCloseAsync(NetworkConnectionContext target, CancellationToken ct) => closer.RequestCloseExactAsync(target,ct);
    }

    private sealed class StubExpiredCleanup(bool refuse, bool fail) : IExpiredCharacterItemCleanupDomainService
    {
        public ValueTask<ExpiredItemCleanupResult> CleanupAsync(
            AccountId accountId, CharacterId characterId, CancellationToken cancellationToken) =>
            fail ? ValueTask.FromException<ExpiredItemCleanupResult>(new IOException("database write failed"))
                : ValueTask.FromResult(new ExpiredItemCleanupResult(!refuse, []));
    }

    private sealed class RejectedLoginAuthentication : Dfo.Server.Abstractions.Authentication.IGameLoginAuthenticationDomainService
    {
        public ValueTask<AccountId?> AuthenticateSessionAsync(OnlineUserId id, string mId, string ticket, CancellationToken ct) =>
            ValueTask.FromResult<AccountId?>(null);
    }

    private sealed class UnusedAccountEntryStateDomainService : IAccountEntryStateDomainService
    {
        public ValueTask<AccountEntryState> LoadAsync(
            AccountId accountId,
            CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Rejected login must not load account state.");

        public ValueTask<AccountSettingsEntryState> LoadSettingsAsync(
            AccountId accountId,
            CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Rejected login must not load account settings.");
    }

    /// <summary>
    /// The entry body with its batch standing in as one state frame; the batch's checks and every frame after the batch
    /// are the production body's. The frames features add to the batch are the production participants'.
    /// </summary>
    private sealed class StubEntryBody : Dfo.Server.Protocol.Game.SelectCharacter.Entry.ISessionEntryBody
    {
        private readonly SelectedCharacterEntryBody production = ProtocolAlgorithmFixture.EntryBody();

        public ValueTask WriteAsync(Dfo.Server.Protocol.Game.SelectCharacter.Entry.SessionEntrySlot slot,
            Dfo.Server.Protocol.Game.SelectCharacter.Entry.SessionEntryState entry,
            Dfo.Server.Protocol.Game.SelectCharacter.Entry.ISessionEntryFrames frames, CancellationToken cancellationToken)
        {
            if (slot == Dfo.Server.Protocol.Game.SelectCharacter.Entry.SessionEntrySlots.BatchOpening)
            {
                SelectedCharacterEntryBody.ValidatePrePublication(entry);
                return frames.RegisterAsync(new StubStateMessage(), cancellationToken);
            }
            return slot == Dfo.Server.Protocol.Game.SelectCharacter.Entry.SessionEntrySlots.BatchBody
                || slot == Dfo.Server.Protocol.Game.SelectCharacter.Entry.SessionEntrySlots.BatchEvents
                || slot == Dfo.Server.Protocol.Game.SelectCharacter.Entry.SessionEntrySlots.BatchWallet
                || slot == Dfo.Server.Protocol.Game.SelectCharacter.Entry.SessionEntrySlots.BatchClosing
                ? ValueTask.CompletedTask
                : production.WriteAsync(slot, entry, frames, cancellationToken);
        }

        private sealed record StubStateMessage : IGameNotiMessage
        {
            public ServerMessageType MessageType => ServerMessageType.GameStateSynchronization;
        }
    }


    /// <summary>The real spawn service's own act: stamp the spawn, then store it when the channel keeps positions.</summary>
    private sealed class Spawn(ISelectedSessionPositionPersistence positions) : ISelectCharacterSpawnDomainService
    {
        public async ValueTask<SelectCharacterResult> PlaceAtSpawnAsync(
            SelectedSessionIdentity session, SelectCharacterResult prepared,
            CancellationToken cancellationToken)
        {
            var spawn = prepared.World.Channel.Spawn;
            var resolved = new CharacterPositionState(
                spawn.TownId, spawn.AreaId, spawn.X, spawn.Y, spawn.Direction);
            var placed = prepared with
            {
                Character = prepared.Character with { Position = resolved },
            };
            if (placed.World.Channel.PersistsPosition)
            {
                await positions.PersistAsync(
                    session.AccountId, session.CharacterId, resolved, cancellationToken)
                    .ConfigureAwait(false);
            }

            return placed;
        }
    }

    private sealed class Preparation(
        SelectCharacterResult result, List<string> ledger, bool failPreparation)
        : ISelectCharacterPreparationDomainService
    {
        public int FullPreparationCalls { get; private set; }
        public ValueTask<ActiveCharacterState> PreflightAsync(
            AccountId accountId, ushort slotIndex, Dfo.Server.Data.Channel.ChannelEntryIdentity channel,
            CancellationToken cancellationToken)
        { ledger.Add("prepare"); return ValueTask.FromResult(result.Character); }
        public ValueTask<SelectCharacterResult> ReadSnapshotAsync(
            ActiveCharacterState selected, AccountId accountId,
            Dfo.Server.Data.Channel.ChannelEntryIdentity channel, CancellationToken cancellationToken)
        {
            FullPreparationCalls++;
            return failPreparation
                ? ValueTask.FromException<SelectCharacterResult>(new IOException("full preparation failed"))
                : ValueTask.FromResult(result);
        }
    }

    private sealed class RefusingPreparation(List<string> ledger) : ISelectCharacterPreparationDomainService
    {
        public ValueTask<ActiveCharacterState> PreflightAsync(
            AccountId accountId, ushort slotIndex, Dfo.Server.Data.Channel.ChannelEntryIdentity channel,
            CancellationToken cancellationToken)
        {
            ledger.Add("prepare");
            return ValueTask.FromException<ActiveCharacterState>(
                new Dfo.Server.Data.Channel.ChannelAdmissionRefusedException(
                    channel, new Dfo.Server.Data.Channel.ChannelAdmissionRefusal(9, "restricted")));
        }
        public ValueTask<SelectCharacterResult> ReadSnapshotAsync(ActiveCharacterState selected,
            AccountId accountId, Dfo.Server.Data.Channel.ChannelEntryIdentity channel,
            CancellationToken cancellationToken) => throw new InvalidOperationException();
    }

    private sealed class InventoryPreparation(
        SelectCharacterResult result, List<string> ledger, bool commitsRefill)
        : ISelectCharacterEntryInventoryDomainService
    {
        /// <summary>
        /// What a refill that actually topped the character up leaves behind.
        /// </summary>
        /// <remarks>
        /// The fixture's own inventory is empty, so a committed change has to be stated here. It
        /// exists so that the frame the handler builds from it -- the bag change the client is told
        /// about -- has something to describe; without it the handler sends nothing and no test can
        /// tell that road from a missing one.
        /// </remarks>
        private static readonly CommittedInventoryUpdateState RefillCommit = new(
            InventoryContainerType.Main,
            [new InventoryItemState(null, 3, StackableItemCore.Create(2, 1001, 1))],
            DateTimeOffset.UnixEpoch);

        public int Claims { get; private set; }
        public int Saves { get; private set; }
        public bool FailSave { get; set; }
        public ValueTask SaveExistingLeaseAsync(SelectedSessionIdentity previousSession,
            CancellationToken cancellationToken)
        {
            if (FailSave) throw new IOException("inventory save failed");
            Saves++;
            return ValueTask.CompletedTask;
        }
        public ValueTask<SelectCharacterResult> PrepareLeaseAsync(
            SelectedSessionIdentity session, SelectCharacterResult current,
            CancellationToken cancellationToken) => ValueTask.FromResult(current);
        public ValueTask<EntryInventoryPreparation> ApplyDailyRefillAsync(
            SelectedSessionIdentity session, SelectCharacterResult current,
            CancellationToken cancellationToken)
        {
            ledger.Add("inventory");
            Claims++;
            return ValueTask.FromResult(new EntryInventoryPreparation(
                current with { CharacterInventory = result.CharacterInventory },
                commitsRefill ? [RefillCommit] : []));
        }
    }

    private sealed class SessionEntry(
        List<string> ledger, bool planPvp, bool failPublication = false)
        : ISelectCharacterSessionEntryDomainService
    {
        public ValueTask<TownParticipantPublicationPlan?> PlanTownPublicationAsync(
            SelectedSessionIdentity session, SelectCharacterResult result,
            CancellationToken cancellationToken) =>
            ValueTask.FromResult(PlanTownPublication(session, result));
        public ValueTask<PvpLobbySynchronizationState?> PlanPvpAsync(
            SelectedSessionIdentity session, SelectCharacterResult result,
            CancellationToken cancellationToken) =>
            ValueTask.FromResult(PlanPvp(session, result));
        public SelectCharacterResult? RuntimeResult { get; private set; }
        public TownParticipantPublicationPlan? PlanTownPublication(
            SelectedSessionIdentity session, SelectCharacterResult result)
        {
            var nearby = result.Session.Adjacent.TownPresence.Others;
            if (nearby.Count == 0)
                return null;

            var spawn = result.World.Channel.Spawn;
            var existing = nearby.Select(other => Participant(
                result with
                {
                    Character = result.Character with
                    {
                        Identity = result.Character.Identity with
                        { CharacterId = other.CharacterId },
                    },
                },
                spawn with { TownId = other.TownId, AreaId = other.AreaId })).ToArray();
            return new TownParticipantPublicationPlan(
                [.. nearby.Select(other => SelectedSessionIdentity.Create(
                    new AccountId(other.CharacterId.Value),
                    other.CharacterId,
                    new NetworkConnectionId($"Game:nearby-{other.CharacterId.Value}"),
                    connectionGeneration: 1,
                    session.ListenerPort))],
                new TownPresenceSynchronizationState(
                    spawn.TownId,
                    spawn.AreaId,
                    Participant(result, spawn),
                    existing));
        }

        public PvpLobbySynchronizationState? PlanPvp(
            SelectedSessionIdentity session, SelectCharacterResult result)
        {
            ledger.Add("plan-pvp");
            return planPvp
                ? new PvpLobbySynchronizationState(
                    [], [], Participant(result))
                : null;
        }

        public PvpParticipantPublicationPlan PlanPvpPublication(
            SelectedSessionIdentity session, SelectCharacterResult result) =>
            new(planPvp ? [new CharacterId(4242)] : [], Participant(result));

        public void Publish(SelectedSessionIdentity session, SelectCharacterResult result)
        {
            if (failPublication) throw new IOException("publication failed");
            RuntimeResult = result;
            ledger.Add("publish");
        }

        public void MarkPvpReady(SelectedSessionIdentity session, SelectCharacterResult result) =>
            ledger.Add("ready");

        private static PvpParticipantEntryState Participant(SelectCharacterResult result)
        {
            var equipment = result.CharacterInventory.Containers
                .SingleOrDefault(value => value.ContainerType == InventoryContainerType.Equipment)
                ?.Items ?? [];
            return new(
                result.Character,
                result.CharacterEntry.Public,
                equipment,
                result.CharacterEntry.Features.Pets);
        }

        private static TownParticipantEntryState Participant(
            SelectCharacterResult result,
            EntrySpawnState spawn)
        {
            var equipment = result.CharacterInventory.Containers
                .SingleOrDefault(value => value.ContainerType == InventoryContainerType.Equipment)
                ?.Items ?? [];
            return new TownParticipantEntryState(
                result.Character,
                result.CharacterEntry.Public,
                equipment,
                result.CharacterEntry.Features.Pets,
                spawn);
        }
    }

    private sealed class QuestEntry(List<string> ledger, bool changes, bool fails = false) : ISelectCharacterQuestEntryDomainService
    {
        public Action<object>? Observed { get; set; }

        public ValueTask<SelectCharacterQuestSynchronization?> SynchronizeAsync(
            SelectedSessionIdentity session, SelectCharacterResult result,
            CancellationToken cancellationToken)
        {
            ledger.Add("quest");
            if (fails)
                return ValueTask.FromException<SelectCharacterQuestSynchronization?>(
                    new IOException("quest synchronization failed"));
            if (changes)
            {
                var updated = result with
                {
                    CharacterEntry = result.CharacterEntry with
                    {
                        Quests = result.CharacterEntry.Quests with
                        { ActiveQuests = [new CharacterQuestProgressState(0, 77, 3)] }
                    }
                };
                var synchronization = new SelectCharacterQuestSynchronization(
                    updated, new AcceptedQuestSynchronizationState(
                        [new AcceptedQuestProgressState(77, 3)]));
                Observed?.Invoke(synchronization);
                return ValueTask.FromResult<SelectCharacterQuestSynchronization?>(synchronization);
            }
            return ValueTask.FromResult<SelectCharacterQuestSynchronization?>(null);
        }
    }

    private sealed class PetEntry(List<string> ledger, bool changes) : ISelectCharacterPetEntryDomainService
    {
        public Action<object>? Observed { get; set; }

        public ValueTask<SelectCharacterPetRevival?> ReviveAsync(
            SelectedSessionIdentity session, SelectCharacterResult result,
            CancellationToken cancellationToken)
        {
            ledger.Add("pet");
            if (changes)
            {
                var updated = result with
                {
                    CharacterEntry = result.CharacterEntry with
                    {
                        Features = result.CharacterEntry.Features with
                        { Pets = [new CharacterPetRuntimeState(88, 1, 0, 0, 0, 0, 0, [], 0)] }
                    }
                };
                var revival = new SelectCharacterPetRevival(updated, new PetRevivalState(session.WireUserId, 88, 1));
                Observed?.Invoke(revival);
                return ValueTask.FromResult<SelectCharacterPetRevival?>(revival);
            }
            return ValueTask.FromResult<SelectCharacterPetRevival?>(null);
        }
    }

    private sealed class CharacterMutations(List<string> ledger) : ISelectedSessionPositionPersistence
    {
        public CharacterPositionState? PersistedPosition { get; private set; }

        public ValueTask PersistAsync(
            AccountId accountId, CharacterId characterId, CharacterPositionState position,
            CancellationToken cancellationToken)
        {
            ledger.Add("position");
            PersistedPosition = position;
            return ValueTask.CompletedTask;
        }
    }

    /// <summary>The selected-session directory, recording the moment a session enters the world.</summary>
    private sealed class RecordingActive(ISelectedSessionDomainService inner, List<string> ledger)
        : ISelectedSessionDomainService
    {
        public SelectedSessionIdentity? Select(SelectedSessionIdentity session) => inner.Select(session);

        public void EnterWorld(SelectedSessionIdentity session)
        {
            ledger.Add("active");
            inner.EnterWorld(session);
        }

        public bool Fence(SelectedSessionIdentity session) => inner.Fence(session);
        public bool ReleaseExact(SelectedSessionIdentity session) => inner.ReleaseExact(session);
        public SelectedSessionIdentity? Find(AccountId accountId) => inner.Find(accountId);
        public SelectedSessionIdentity? FindByCharacter(CharacterId characterId) => inner.FindByCharacter(characterId);
        public SelectedSessionIdentity? FindByWireUserId(ushort wireUserId) => inner.FindByWireUserId(wireUserId);
        public SelectedSessionIdentity? FindByConnection(NetworkConnectionId connectionId) => inner.FindByConnection(connectionId);
        public SelectedSessionStanding? StandingOf(SelectedSessionIdentity session) => inner.StandingOf(session);
        public bool IsInWorld(SelectedSessionIdentity session) => inner.IsInWorld(session);
        public bool IsSelected(SelectedSessionIdentity session) => inner.IsSelected(session);
        public bool TryGetInWorld(CharacterId characterId, [NotNullWhen(true)] out SelectedSessionIdentity? session) =>
            inner.TryGetInWorld(characterId, out session);
        public bool TryGetInWorld(ushort wireUserId, [NotNullWhen(true)] out SelectedSessionIdentity? session) =>
            inner.TryGetInWorld(wireUserId, out session);
        public bool TryGetInWorld(NetworkConnectionId connectionId, [NotNullWhen(true)] out SelectedSessionIdentity? session) =>
            inner.TryGetInWorld(connectionId, out session);
    }

    /// <summary>
    /// The departure the selection calls, standing in for the participants: it records the call, releases the exact
    /// session the way the departure's fixed end does, and hands what a case says the departure announced to the
    /// real notice delivery.
    /// </summary>
    private sealed class RecordingDeparture(
        ISelectedSessionDomainService directory, List<string> ledger)
        : ICommandSessionDeparture
    {
        public List<(SelectedSessionIdentity Session, bool NotifyOwner)> Calls { get; } = [];
        public List<SelectedSessionIdentity?> SelectedOwnersAtCall { get; } = [];
        public SelectedSessionIdentity? FailureSession { get; set; }

        /// <summary>What the departure announces; nothing unless a case needs people around the session.</summary>
        public Func<SelectedSessionIdentity, IReadOnlyList<ISessionDepartureNotice>>? Notices { get; set; }

        public ISessionDepartureNoticeDelivery Delivery { get; set; } = null!;

        public void RecordDisconnectedDeliveryFailure(CommandExecutionContext context, Exception cause) =>
            throw new NotSupportedException("No departure in these cases fails its delivery.");

        public async ValueTask<SessionDepartureResult> DepartAsync(CommandExecutionContext context,
            SelectedSessionIdentity session, bool notifyOwner, CancellationToken cancellationToken)
        {
            ledger.Add("cleanup");
            Calls.Add((session, notifyOwner));
            SelectedOwnersAtCall.Add(directory.Find(session.AccountId));
            if (FailureSession == session)
                throw new IOException("cleanup failed");
            _ = directory.ReleaseExact(session);
            var notices = Notices?.Invoke(session) ?? [];
            if (notices.Count > 0)
                await Delivery.DeliverAsync(notices, cancellationToken);
            return new SessionDepartureResult(notices);
        }
    }

    /// <summary>
    /// A real registration adapter under the workflow (TASK-25): every call goes to the real protocol sender over it,
    /// and the ledger word for a send is written at its registration point, before it is encoded, as the old double
    /// wrote it at the call. The failure switches make the chosen direct messages fail to encode where they are
    /// registered, with the exceptions the old double threw; <c>blockStatic</c> holds the first static message at its
    /// registration point until released.
    /// </summary>
    private sealed class RecordingSender : IGameMessageSender
    {
        private readonly RecordedOutbound outbound = new();
        private readonly List<string> ledger;
        private readonly bool blockStatic;
        private bool failingStatic;

        public RecordingSender(
            List<string> ledger, bool failTrailingLocks, bool failPvp,
            bool failPvpTarget, bool failStatic, bool blockStatic)
        {
            this.ledger = ledger;
            this.blockStatic = blockStatic;
            FailStatic = failStatic;
            outbound.FailAny(_ => failingStatic, () => new IOException("static delivery failed"));
            if (failPvp)
                outbound.FailAny(message => FirstDirect(message) == "PvpLobbySnapshotMessage",
                    () => new IOException("PvP direct delivery failed"));
            if (failTrailingLocks)
                outbound.FailAny(message => FirstDirect(message) == "TrailingEquipmentLockSnapshotMessage",
                    () => new IOException("required delivery failed"));
            // The Networking sender owns target isolation; a target transport failure is
            // represented here by a completed best-effort batch.
            _ = failPvpTarget;
        }

        public List<(NetworkConnectionId Target, GuildDungeonInfoMessage Message)> GuildDungeon { get; } = [];
        public List<(NetworkConnectionId Target, WeaknessProjectionNotification Message)> Weakness { get; } = [];
        public List<(NetworkConnectionId Target, IGameServerMessage Message)> DirectMessages { get; } = [];
        public bool FailStatic { get; set; }
        private readonly TaskCompletionSource staticRelease = new(
            TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource StaticEntered { get; } = new(
            TaskCreationOptions.RunContinuationsAsynchronously);
        public void ReleaseStatic() => staticRelease.TrySetResult();

        /// <summary>State messages that reached the registration point.</summary>
        public int StateMessageCount { get; private set; }

        /// <summary>Every CMD and NOTI that reached the registration point, in order.</summary>
        public List<IGameServerMessage> Registered { get; } = [];

        public ValueTask SendCmdAsync(
            NetworkConnectionId connectionId, IGameCmdMessage message,
            CancellationToken cancellationToken) =>
            SendClassifiedAsync(connectionId, message, () => outbound.Game.SendCmdAsync(connectionId, message, cancellationToken));

        public ValueTask SendNotiAsync(
            NetworkConnectionId connectionId, IGameNotiMessage message,
            CancellationToken cancellationToken) =>
            SendClassifiedAsync(connectionId, message, () => outbound.Game.SendNotiAsync(connectionId, message, cancellationToken));

        private async ValueTask SendClassifiedAsync(NetworkConnectionId target, IGameServerMessage message, Func<ValueTask> register)
        {
            Registered.Add(message);
            var firstStatic = false;
            if (message.MessageType == ServerMessageType.GameStateSynchronization)
            {
                StateMessageCount++;
                if (StateMessageCount == 1)
                {
                    firstStatic = true;
                    ledger.Add("static");
                    if (blockStatic)
                    {
                        StaticEntered.TrySetResult();
                        await staticRelease.Task;
                    }
                }
            }
            else if (message is WeaknessProjectionNotification weakness)
            {
                Weakness.Add((target, weakness));
                ledger.Add("weakness");
            }
            else if (message is GuildDungeonInfoMessage guildDungeon)
            {
                GuildDungeon.Add((target, guildDungeon));
                ledger.Add("guild-dungeon");
            }
            else ledger.Add("message");
            failingStatic = firstStatic && FailStatic;
            try
            {
                await register();
            }
            finally
            {
                failingStatic = false;
            }
        }

        public ValueTask SendExplicitAsync(
            NetworkConnectionId connectionId, GameExplicitMessageDelivery delivery,
            CancellationToken cancellationToken)
        {
            DirectMessages.AddRange(delivery.RequiredDirectMessages.Select(message => (connectionId, message)));
            if (delivery.RequiredDirectMessages.Count == 0
                && delivery.BestEffortTargets.Count == 0)
                return outbound.Game.SendExplicitAsync(connectionId, delivery, cancellationToken);
            var messageName = delivery.RequiredDirectMessages.FirstOrDefault()?.GetType().Name;
            var premium = messageName == "PremiumServiceStateMessage";
            var trailing = messageName == "TrailingEquipmentLockSnapshotMessage";
            // The bag change the refill produced. Named apart from the rest because it is the one
            // frame two protocols now share, and "it still goes out here" is what says the lift did
            // not quietly drop the entry path's use of it.
            var delta = messageName == "InventoryDeltaMessage";
            var pvp = messageName == "PvpLobbySnapshotMessage";
            var rejection = messageName == "EntryAdmissionRejectedCommandMessage";
            var target = delivery.BestEffortTargets.Count > 0;
            ledger.Add(rejection ? "x08"
                : pvp ? "pvp"
                : target ? "target"
                : trailing ? "x11"
                : premium ? "premium"
                : delta ? "delta"
                : "pre");
            return outbound.Game.SendExplicitAsync(connectionId, delivery, cancellationToken);
        }

        /// <summary>The type name of the first direct message of the explicit delivery <paramref name="message"/> is a direct message of.</summary>
        private string? FirstDirect(IServerNetworkMessage message) =>
            outbound.ExplicitInFlight is { } delivery && delivery.RequiredDirectMessages.Any(direct => ReferenceEquals(direct, message))
                ? delivery.RequiredDirectMessages[0].GetType().Name
                : null;
    }

    /// <summary>Stands in for the notification service, and keeps the fan-out in the ledger.</summary>
    /// <remarks>
    /// The PvP publication used to leave through the sender, which is why the ledger has a
    /// "target" in it. It leaves through here now, and it records the same word at the same point
    /// -- so what these cases assert about the order of the entry sequence keeps meaning what it
    /// meant. What became of each recipient is not this file's subject; the notification cases
    /// cover that.
    /// </remarks>
    private sealed class RecordingNotifications(
        List<string> ledger,
        bool failFirstTownPublication) : Dfo.Server.Testing.ProjectionEventService
    {
        private int townPublicationAttempts;

        public List<(NotificationAudience Audience, object Notification)> Published { get; } = [];

        public override ValueTask<NotificationDelivery> ProjectAsync<TNotification>(
            NotificationAudience audience,
            TNotification notification,
            CancellationToken cancellationToken)
        {
            // This fixture has no raid session to resume. An arrival check yields no frames.
            if (notification is Dfo.Server.Protocol.Game.AntonRaid.AntonRaidSessionArrived)
                return ValueTask.FromResult(new NotificationDelivery([]));

            ledger.Add(notification is UsageQuotaViewChanged quota ? $"quota:{quota.Family}" : "target");
            Published.Add((audience, notification));
            var attempts = audience is NotificationAudience.TheseSessions exact
                ? exact.Sessions.Select(session =>
                    new NotificationAttempt(
                        session.CharacterId,
                        failFirstTownPublication
                            && notification is TownParticipantPublished
                            && Interlocked.Increment(ref townPublicationAttempts) == 1
                            ? NotificationOutcome.Failed
                            : NotificationOutcome.Registered))
                    .ToArray()
                : [];
            return ValueTask.FromResult(new NotificationDelivery(attempts));
        }
    }

    private sealed class RecordingPartyTownProjectionDelivery(List<string> ledger)
        : IPartyTownProjectionDelivery
    {
        public ValueTask RefreshMovedPartyAsync(
            SelectedSessionIdentity mover,
            Dfo.Server.Data.Parties.PartyDirectoryScope? previousScope,
            CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask RefreshObservedPartiesAsync(
            IReadOnlyList<SelectedSessionIdentity> recipients,
            CancellationToken cancellationToken)
        {
            ledger.Add(
                $"party:{string.Join(',', recipients.Select(value => value.CharacterId.Value))}");
            return ValueTask.CompletedTask;
        }
    }

    /// <summary>
    /// A real closer (TASK-25): the close is registered in the job's outbox and read back from it; the ledger word and
    /// the callback come right after, at the registration point.
    /// </summary>
    private sealed class RecordingCloser(List<string> ledger) : INetworkConnectionCloser
    {
        private readonly RecordedOutbound outbound = new();
        public List<NetworkConnectionId> Closed => [.. outbound.Closes];
        public Func<ValueTask>? OnClose { get; set; }

        public async ValueTask RequestCloseExactAsync(NetworkConnectionContext expected, CancellationToken ct)
        {
            await outbound.Closer.RequestCloseExactAsync(expected, ct);
            await ClosedAsync();
        }

        public async ValueTask RequestCloseAsync(
            NetworkConnectionId connectionId, CancellationToken cancellationToken)
        {
            await outbound.Closer.RequestCloseAsync(connectionId, cancellationToken);
            await ClosedAsync();
        }

        private ValueTask ClosedAsync()
        {
            ledger.Add("close");
            return OnClose?.Invoke() ?? ValueTask.CompletedTask;
        }
    }

    private sealed class EmptyCurrentViews : ISelectedCharacterCurrentViewDomainService
    {
        public ValueTask<SelectCharacterResult?> TryLoadAsync(
            SelectedSessionIdentity session, CancellationToken cancellationToken) =>
            ValueTask.FromResult<SelectCharacterResult?>(null);
    }
}
