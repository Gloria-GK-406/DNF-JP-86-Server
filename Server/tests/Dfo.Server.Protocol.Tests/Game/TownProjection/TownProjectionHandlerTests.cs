using Dfo.Server.Application.World;
using Dfo.Server.Testing;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Characters;
using Dfo.Server.Application.Sessions;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.DungeonSelection;
using Dfo.Server.Protocol.Game.ExpertJobs;
using Dfo.Server.Protocol.Game.Party;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Protocol.Game.TownProjection;
using Dfo.Server.Protocol.Tests.Game.SelectCharacter;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dfo.Server.Protocol.Tests.Game.TownProjection;

/// <summary>
/// The two handlers that move a character: which area it walks into, and where it stands.
/// </summary>
/// <remarks>
/// Both ask the service that owns where a character is standing, and both report their movement to
/// it. The session snapshot still carries a copy of the position, but nothing refreshes that copy
/// any more -- it is whatever entry put there, for as long as the session lasts. So a handler that
/// went back to reading it would not throw and would not crash: it would quietly answer with the
/// place the character entered at. That is the mistake these two tests exist to catch, and it is
/// why the service here is arranged to hold a position that differs from the snapshot's in every
/// field. Reading the wrong one produces a recognisably wrong answer rather than coinciding with
/// the right one.
///
/// The real <see cref="OnlineCharacterRuntimeDomainService"/> is used rather than a double, because what
/// is under test is these handlers being wired to the thing that actually owns the position.
/// </remarks>
public sealed class TownProjectionHandlerTests
{
    /// <summary>
    /// Walking into another area moves the character the service owns, facing as they were.
    /// </summary>
    /// <remarks>
    /// The facing is the assertion that separates the two sources. This command does not carry one,
    /// so the direction the client is told belongs to whoever holds the character's position; the
    /// stale snapshot's copy still says whatever entry placed them at.
    /// </remarks>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task A_crossing_moves_the_character_the_service_owns(bool transient, bool refuseWrite)
    {
        await TestGameplay.RunAsync(async () =>
        {
            var positions = Standing(out var placed);
            var before = positions.PositionOf(Identity.CharacterId);
            var persistence = new RecordingPersistence { Refuse = refuseWrite };
            var presenceRegistry = placed;
            var previousMember = ((ITownAreaDomainService)presenceRegistry).Find(Identity.CharacterId);
            var sender = new RecordingSender();
            var notifications = new RecordingNotifications();
            var sessions = new OneSession(Identity);
            var runtimes = new OneRuntimeSession(Entry());
            var handler = TownMovementTestDriver.Area(
                sessions,
                runtimes,
                positions,
                presenceRegistry,
                new OneChannel(transient),
                new EveryTownDeclared(),
                new TownMovementTestDriver.ProjectionInput(
                    presenceRegistry,
                    sessions,
                    runtimes,
                    notifications,
                    new NoopPartyTownProjectionDelivery(),
                    sender,
                    new EveryTownDeclared()),
                NullLogger<SetUserAreaHandler>.Instance, persistence);

            if (refuseWrite)
            {
                await Assert.ThrowsAsync<IOException>(() => handler.HandleAsync(Dispatch(),
                    new SetUserAreaRequest(GameMessageMetadata.Empty, CrossedTownId, CrossedAreaId, CrossedX, CrossedY),
                    CancellationToken.None).AsTask());
                Assert.Equal(before, positions.PositionOf(Identity.CharacterId));
                Assert.Equal(previousMember, ((ITownAreaDomainService)presenceRegistry).Find(Identity.CharacterId));
                Assert.Empty(sender.Sent);
                return;
            }
            await handler.HandleAsync(
                Dispatch(),
                new SetUserAreaRequest(
                    GameMessageMetadata.Empty, CrossedTownId, CrossedAreaId, CrossedX, CrossedY),
                CancellationToken.None);

            Assert.Equal(transient ? null : positions.PositionOf(Identity.CharacterId), persistence.Saved);
            var area = sender.Sent.OfType<UserAreaNotification>().Single();
            Assert.Equal(CrossedAreaId, area.AreaId);
            Assert.Equal(CrossedTownId, area.Spawn.TownId);
            Assert.Equal(CrossedX, area.Spawn.X);
            Assert.Equal(CrossedY, area.Spawn.Y);

            var users = sender.Sent.OfType<AreaUsersNotification>().Single();
            Assert.Equal(CrossedTownId, users.TownId);
            Assert.Equal(CrossedAreaId, users.AreaId);
            var presence = Assert.Single(users.Users);
            Assert.Equal(CrossedX, presence.X);
            Assert.Equal(CrossedY, presence.Y);
            Assert.Equal(WalkedDirection, presence.Direction);

            Assert.Equal(
                new CharacterPositionState(
                    CrossedTownId, CrossedAreaId, CrossedX, CrossedY, WalkedDirection),
                positions.PositionOf(Identity.CharacterId));
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_refused_channel_crossing_restores_the_actual_location_without_writing_or_transferring(bool saintHorn)
    {
        await TestGameplay.RunAsync(async () =>
        {
            var positions = Standing(out var placed);
            var before = positions.PositionOf(Identity.CharacterId);
            var presence = placed;
            var membership = ((ITownAreaDomainService)presence).Find(Identity.CharacterId);
            var sender = new RecordingSender();
            var notifications = new RecordingNotifications();
            var persistence = new RecordingPersistence();
            var sessions = new OneSession(Identity);
            var currentViews = new OneRuntimeSession(Entry());
            var towns = new EveryTownDeclared(allowEntry: false);
            var handler = TownMovementTestDriver.Area(sessions, currentViews, positions, presence,
                new OneChannel(saintHorn), towns,
                new TownMovementTestDriver.ProjectionInput(presence, sessions, currentViews, notifications,
                    new NoopPartyTownProjectionDelivery(), sender, towns),
                NullLogger<SetUserAreaHandler>.Instance, persistence);
            await handler.HandleAsync(Dispatch(), new SetUserAreaRequest(GameMessageMetadata.Empty,
                saintHorn ? (byte)2 : (byte)17, 1, CrossedX, CrossedY), default);
            Assert.Equal(before, positions.PositionOf(Identity.CharacterId));
            Assert.Equal(membership, ((ITownAreaDomainService)presence).Find(Identity.CharacterId));
            Assert.Null(persistence.Saved);
            Assert.Empty(notifications.Published);
            Assert.Collection(sender.Sent,
                message =>
                {
                    var area = Assert.IsType<UserAreaNotification>(message);
                    Assert.Equal(before!.TownId, area.Spawn.TownId);
                    Assert.Equal(before.AreaId, area.AreaId);
                    Assert.Equal(before.X, area.Spawn.X);
                    Assert.Equal(before.Y, area.Spawn.Y);
                },
                message => Assert.Equal(saintHorn ? "请切换频道离开圣者之鸣号。" : "请切换到圣者之鸣号频道后进入。",
                    Assert.IsType<GameServerNoticeMessage>(message).Text));
        });
    }

    [Fact]
    public async Task Crossing_areas_removes_the_mover_from_the_old_peers_and_publishes_to_the_new_peers()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var oldPeer = PeerIdentity(61, "old");
            var secondOldPeer = PeerIdentity(65, "old-second");
            var newPeer = PeerIdentity(62, "new");
            var otherListenerOldPeer = PeerIdentity(63, "old-other-listener", listenerPort: 10011);
            var otherListenerNewPeer = PeerIdentity(64, "new-other-listener", listenerPort: 10011);
            var sessions = Dfo.Server.Testing.TestSessions.Directory(out var onlineState);
            var identity = sessions.EnterWorldWithConnection(onlineState, Identity);
            oldPeer = sessions.EnterWorldWithConnection(onlineState, oldPeer);
            secondOldPeer = sessions.EnterWorldWithConnection(onlineState, secondOldPeer);
            newPeer = sessions.EnterWorldWithConnection(onlineState, newPeer);
            otherListenerOldPeer = sessions.EnterWorldWithConnection(onlineState, otherListenerOldPeer);
            otherListenerNewPeer = sessions.EnterWorldWithConnection(onlineState, otherListenerNewPeer);
            var currentViews = new FixedCurrentViews();
            currentViews.Publish(identity, EntryFor(identity, WalkedTownId, WalkedAreaId, WalkedX));
            currentViews.Publish(oldPeer, EntryFor(oldPeer, WalkedTownId, WalkedAreaId, x: 700));
            currentViews.Publish(secondOldPeer, EntryFor(secondOldPeer, WalkedTownId, WalkedAreaId, x: 750));
            currentViews.Publish(newPeer, EntryFor(newPeer, CrossedTownId, CrossedAreaId, x: 800));
            currentViews.Publish(otherListenerOldPeer,
                EntryFor(otherListenerOldPeer, WalkedTownId, WalkedAreaId, x: 900));
            currentViews.Publish(otherListenerNewPeer,
                EntryFor(otherListenerNewPeer, CrossedTownId, CrossedAreaId, x: 950));
            var positions = Standing(out var placed, identity);
            positions.Begin(
                oldPeer,
                new CharacterPositionState(
                    WalkedTownId, WalkedAreaId, 700, 300, WalkedDirection), 100);
            positions.Begin(
                secondOldPeer,
                new CharacterPositionState(
                    WalkedTownId, WalkedAreaId, 750, 300, WalkedDirection), 100);
            positions.Begin(
                newPeer,
                new CharacterPositionState(
                    CrossedTownId, CrossedAreaId, 800, 300, WalkedDirection), 100);
            positions.Begin(
                otherListenerOldPeer,
                new CharacterPositionState(
                    WalkedTownId, WalkedAreaId, 900, 300, WalkedDirection), 100);
            positions.Begin(
                otherListenerNewPeer,
                new CharacterPositionState(
                    CrossedTownId, CrossedAreaId, 950, 300, WalkedDirection), 100);
            var presence = placed;
            presence.Admit(new SessionPresence(
                oldPeer.CharacterId,
                oldPeer.ListenerPort,
                WalkedTownId,
                WalkedAreaId,
                StandingInTown: true,
                oldPeer,
                ChannelId: 10));
            presence.Admit(new SessionPresence(
                secondOldPeer.CharacterId,
                secondOldPeer.ListenerPort,
                WalkedTownId,
                WalkedAreaId,
                StandingInTown: true,
                secondOldPeer,
                ChannelId: 10));
            presence.Admit(new SessionPresence(
                newPeer.CharacterId,
                newPeer.ListenerPort,
                CrossedTownId,
                CrossedAreaId,
                StandingInTown: true,
                newPeer,
                ChannelId: 10));
            presence.Admit(new SessionPresence(
                otherListenerOldPeer.CharacterId,
                otherListenerOldPeer.ListenerPort,
                WalkedTownId,
                WalkedAreaId,
                StandingInTown: true,
                otherListenerOldPeer,
                ChannelId: 99));
            presence.Admit(new SessionPresence(
                otherListenerNewPeer.CharacterId,
                otherListenerNewPeer.ListenerPort,
                CrossedTownId,
                CrossedAreaId,
                StandingInTown: true,
                otherListenerNewPeer,
                ChannelId: 99));
            var order = new List<string>();
            var sender = new RecordingSender(order);
            var notifications = new RecordingNotifications(order);
            var partyProjection = new RecordingPartyTownProjectionDelivery(order);
            // This observation starts at the town-transfer protocol stage. Business crossing
            // remains covered through the real CMD in the other area-change cases above.
            var previous = ((ITownAreaDomainService)presence).Find(identity.CharacterId)!;
            Assert.NotNull(await Dfo.Server.Testing.ProtocolAlgorithmFixture.TownTransit(null, sessions, presence, positions)
                .CrossAsync(identity, 10, CrossedTownId, CrossedAreaId, CrossedX, CrossedY, true, CancellationToken.None));
            await TownMovementProjection.TownProjectTransferAsync(
                sessions, presence, new global::Dfo.Server.Testing.TestCommandProjections(notifications), partyProjection,
                currentViews, Dfo.Server.Testing.ProtocolAlgorithmFixture.Default<Dfo.Server.Abstractions.Marriage.IMarriageHousingQueryDomainService>(),
                new Dfo.Server.Testing.ProtocolAlgorithmFixture.Outbox(sender),
                identity.ConnectionId, identity, (await currentViews.TryLoadAsync(identity, default))!, previous, CancellationToken.None);

            var expertStores = Assert.Single(notifications.Published, item => item.Notification is ExpertStoreArrival);
            Assert.Equal(identity, Assert.IsType<ExpertStoreArrival>(expertStores.Notification).Viewer);
            Assert.Equal([identity], Assert.IsType<NotificationAudience.TheseSessions>(expertStores.Audience).Sessions);
            Assert.Collection(
                notifications.Published.Where(item => item.Notification is not (PrivateStoreArrival or ExpertStoreArrival)),
                item =>
                {
                    Assert.Equal([identity], Assert.IsType<NotificationAudience.TheseSessions>(item.Audience).Sessions);
                    var arrival = Assert.IsType<TownAreaEntered>(item.Notification);
                    Assert.Equal(identity, arrival.Session);
                    Assert.Equal(new TownAreaKey(10, CrossedTownId, CrossedAreaId), arrival.Area);
                },
                item =>
                {
                    Assert.Equal(
                        [oldPeer.CharacterId],
                        Assert.IsType<NotificationAudience.TheseSessions>(item.Audience).Sessions
                            .Select(value => value.CharacterId));
                    var roster = Assert.IsType<TownAreaRosterReconciled>(item.Notification);
                    Assert.Equal(WalkedTownId, roster.TownId);
                    Assert.Equal(WalkedAreaId, roster.AreaId);
                    Assert.Equal(
                        [oldPeer.WireUserId, secondOldPeer.WireUserId],
                        roster.RemainingUsers.Select(user => user.WireUserId));
                },
                item =>
                {
                    Assert.Equal(
                        [secondOldPeer.CharacterId],
                        Assert.IsType<NotificationAudience.TheseSessions>(item.Audience).Sessions
                            .Select(value => value.CharacterId));
                    var roster = Assert.IsType<TownAreaRosterReconciled>(item.Notification);
                    Assert.Equal(WalkedTownId, roster.TownId);
                    Assert.Equal(WalkedAreaId, roster.AreaId);
                    Assert.Equal(
                        [secondOldPeer.WireUserId, oldPeer.WireUserId],
                        roster.RemainingUsers.Select(user => user.WireUserId));
                },
                item =>
                {
                    Assert.Equal(
                        [newPeer.CharacterId],
                        Assert.IsType<NotificationAudience.TheseSessions>(item.Audience).Sessions
                            .Select(value => value.CharacterId));
                    var published = Assert.IsType<TownParticipantPublished>(item.Notification);
                    Assert.Equal(identity.CharacterId, published.State.Newcomer.Character.Identity.CharacterId);
                    Assert.Equal(
                        newPeer.CharacterId,
                        Assert.Single(published.State.ExistingCharacters).Character.Identity.CharacterId);
                });
            Assert.Collection(
                sender.Sent,
                message => Assert.IsType<UserAreaNotification>(message),
                message => Assert.IsType<CurrentUserStateMessage>(message),
                message => Assert.IsType<TownReadyStateMessage>(message),
                message => Assert.IsType<UserVisibilityMessage>(message),
                message => Assert.IsType<UserAreaNotification>(message),
                message => Assert.IsType<AreaUsersNotification>(message),
                message => Assert.Equal(newPeer.CharacterId,
                    Assert.IsType<CurrentUserStateMessage>(message).Character.Identity.CharacterId));
            Assert.Equal(
                [
                    "town-direct",
                    "notify:TownAreaEntered",
                    // The newcomer's own town frames are out before it hears of the stalls there.
                    "notify:PrivateStoreArrival",
                    "notify:ExpertStoreArrival",
                    "notify:TownAreaRosterReconciled",
                    "notify:TownAreaRosterReconciled",
                    "notify:TownParticipantPublished",
                    "party:62",
                    "party:60",
                    "party-move:60@10:3:6",
                ],
                order);
        });
    }

    /// <summary>
    /// A step moves the character the service owns, in the area the service says they are in.
    /// </summary>
    /// <remarks>
    /// The answer to this frame is the client's own report handed back, so it cannot tell the two
    /// sources apart. The town and area can: this command carries neither, so they come from
    /// wherever the step is applied, and the snapshot's copy is still the town the character
    /// entered in rather than the one they have since crossed into.
    /// </remarks>
    [Fact]
    public async Task A_step_moves_the_character_the_service_owns()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var positions = Standing(out var placed);
            var presence = placed;
            var sender = new RecordingSender();
            var notifications = new RecordingNotifications();
            var sessions = new OneSession(Identity);
            var runtimes = new OneRuntimeSession(Entry());
            var handler = TownMovementTestDriver.Position(
                sessions,
                positions,
                presence,
                new TownMovementTestDriver.ProjectionInput(
                    presence,
                    sessions,
                    runtimes,
                    notifications,
                    new NoopPartyTownProjectionDelivery(),
                    sender,
                    new EveryTownDeclared()),
                NullLogger<SetUserPositionHandler>.Instance);

            await handler.HandleAsync(
                Dispatch(),
                new SetUserPositionRequest(
                    GameMessageMetadata.Empty, SteppedX, SteppedY, SteppedDirection, Trailer),
                CancellationToken.None);

            Assert.Equal(
                new CharacterPositionState(
                    WalkedTownId, WalkedAreaId, SteppedX, SteppedY, SteppedDirection),
                positions.PositionOf(Identity.CharacterId));

            var answer = Assert.IsType<UserPositionNotification>(Assert.Single(sender.Sent));
            Assert.Equal(SteppedX, answer.X);
            Assert.Equal(SteppedY, answer.Y);
            Assert.Equal(SteppedDirection, answer.Direction);
            Assert.Equal(Trailer, answer.Trailer);
        });
    }

    [Fact]
    public async Task A_step_is_published_to_the_other_characters_in_the_area()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var sessions = Dfo.Server.Testing.TestSessions.Directory(out var onlineState);
            var identity = sessions.EnterWorldWithConnection(onlineState, Identity);
            var positions = Standing(out var placed, identity);
            var presence = placed;
            var peer = PeerIdentity(61, "peer");
            peer = sessions.EnterWorldWithConnection(onlineState, peer);
            var otherListenerPeer = PeerIdentity(62, "other-listener", listenerPort: 10011);
            otherListenerPeer = sessions.EnterWorldWithConnection(onlineState, otherListenerPeer);
            presence.Admit(new SessionPresence(
                peer.CharacterId,
                peer.ListenerPort,
                WalkedTownId,
                WalkedAreaId,
                StandingInTown: true,
                peer,
                ChannelId: 10));
            presence.Admit(new SessionPresence(
                otherListenerPeer.CharacterId,
                otherListenerPeer.ListenerPort,
                WalkedTownId,
                WalkedAreaId,
                StandingInTown: true,
                otherListenerPeer,
                ChannelId: 99));
            var notifications = new RecordingNotifications();
            var sender = new RecordingSender();
            var runtimes = new OneRuntimeSession(Entry());
            var handler = TownMovementTestDriver.Position(
                sessions,
                positions,
                presence,
                new TownMovementTestDriver.ProjectionInput(
                    presence,
                    sessions,
                    runtimes,
                    notifications,
                    new NoopPartyTownProjectionDelivery(),
                    sender,
                    new EveryTownDeclared()),
                NullLogger<SetUserPositionHandler>.Instance);

            await handler.HandleAsync(
                Dispatch(),
                new SetUserPositionRequest(
                    GameMessageMetadata.Empty, SteppedX, SteppedY, SteppedDirection, Trailer),
                CancellationToken.None);

            var (audience, notification) = Assert.Single(notifications.Published);
            Assert.Equal(
                [new CharacterId(61)],
                Assert.IsType<NotificationAudience.TheseSessions>(audience).Sessions
                    .Select(value => value.CharacterId));
            var changed = Assert.IsType<TownPositionChanged>(notification);
            Assert.Equal(Identity.WireUserId, changed.WireUserId);
            Assert.Equal(SteppedX, changed.X);
            Assert.Equal(SteppedY, changed.Y);
            Assert.Equal(SteppedDirection, changed.Direction);
        });
    }

    [Fact]
    public async Task A_step_does_not_follow_a_stale_presence_to_a_replacement_listener()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var sessions = Dfo.Server.Testing.TestSessions.Directory(out var onlineState);
            var identity = sessions.EnterWorldWithConnection(onlineState, Identity);
            var positions = Standing(out var placed, identity);
            var presence = placed;
            // An area lease is the connection generation alone, and two connections can stand at the
            // same generation; the stale record keeps an earlier one so that only the session decides.
            var oldPeer = PeerIdentity(61, "peer-old") with { ConnectionGeneration = 1 };
            presence.Admit(new SessionPresence(
                oldPeer.CharacterId,
                oldPeer.ListenerPort,
                WalkedTownId,
                WalkedAreaId,
                StandingInTown: true,
                oldPeer,
                ChannelId: 10));
            sessions.Select(oldPeer);
            sessions.EnterWorldWithConnection(onlineState, oldPeer with
            {
                ConnectionId = new NetworkConnectionId("peer-replacement"),
                ConnectionGeneration = 2,
                ListenerPort = 10011,
            });
            var notifications = new RecordingNotifications();
            var sender = new RecordingSender();
            var runtimes = new OneRuntimeSession(Entry());
            var handler = TownMovementTestDriver.Position(
                sessions,
                positions,
                presence,
                new TownMovementTestDriver.ProjectionInput(
                    presence,
                    sessions,
                    runtimes,
                    notifications,
                    new NoopPartyTownProjectionDelivery(),
                    sender,
                    new EveryTownDeclared()),
                NullLogger<SetUserPositionHandler>.Instance);

            await handler.HandleAsync(
                Dispatch(),
                new SetUserPositionRequest(
                    GameMessageMetadata.Empty, SteppedX, SteppedY, SteppedDirection, Trailer),
                CancellationToken.None);

            Assert.Empty(notifications.Published);
        });
    }

    /// <summary>Where entry placed them, which is the copy the session snapshot keeps.</summary>
    private const byte PlacedTownId = 9;
    private const byte PlacedAreaId = 8;
    private const short PlacedX = 77;
    private const short PlacedY = 66;
    private const byte PlacedDirection = 4;

    /// <summary>Where they have since walked to, which only the service knows.</summary>
    private const byte WalkedTownId = 3;
    private const byte WalkedAreaId = 6;
    private const short WalkedX = 902;
    private const short WalkedY = 388;
    private const byte WalkedDirection = 7;

    /// <summary>The area the crossing under test asks for.</summary>
    private const byte CrossedTownId = 5;
    private const byte CrossedAreaId = 2;
    private const short CrossedX = 100;
    private const short CrossedY = 200;

    /// <summary>The step under test.</summary>
    private const short SteppedX = 410;
    private const short SteppedY = 275;
    private const byte SteppedDirection = 5;
    private const ushort Trailer = 104;

    /// <summary>The area state the channel's spawn carries, which the crossing reuses.</summary>
    private const byte SpawnAreaState = 7;

    /// <summary>
    /// The service, holding a character who entered in one town and has since crossed and walked.
    /// </summary>
    /// <remarks>
    /// Built by reporting movement rather than by placing the answer directly, because that is how
    /// the position gets there in production: entry places it once and every later frame reports a
    /// move. It is also what leaves the snapshot behind -- the copy entry took is never revisited.
    /// </remarks>
    private static OnlineCharacterRuntimeDomainService Standing(out SessionPresenceDomainService presence, SelectedSessionIdentity? selected = null)
    {
        var identity = selected ?? Identity;
        presence = new SessionPresenceDomainService();
        var positions = new OnlineCharacterRuntimeDomainService(TimeProvider.System, presence.Locations);
        positions.Begin(
            identity,
            new TownAreaKey(10, PlacedTownId, PlacedAreaId),
            new CharacterPositionState(
                PlacedTownId, PlacedAreaId, PlacedX, PlacedY, PlacedDirection),
            true,
            100);
        positions.CrossInto(identity, new TownAreaKey(10, WalkedTownId, WalkedAreaId), 500, 400, true);
        positions.StepTo(identity, WalkedX, WalkedY, WalkedDirection);
        return positions;
    }

    /// <summary>
    /// A published session whose copy of the position is the one entry took, and stale.
    /// </summary>
    private static SelectCharacterResult Entry()
    {
        var result = SelectCharacterPayloadTestData.Create();
        return result with
        {
            Character = result.Character with
            {
                Position = new CharacterPositionState(
                    PlacedTownId, PlacedAreaId, PlacedX, PlacedY, PlacedDirection),
            },
            World = result.World with
            {
                Channel = new ChannelEntryPolicyState(
                    ChannelId: 10,
                    Spawn: new EntrySpawnState(
                        TownId: 1, AreaId: 1, X: 100, Y: 100,
                        Direction: 0, AreaState: SpawnAreaState, IsTransient: false),
                    PersistsPosition: true,
                    SkillGroup: SkillGroup.Pve),
            },
        };
    }

    private static SelectCharacterResult EntryFor(
        SelectedSessionIdentity identity,
        byte townId,
        byte areaId,
        short x)
    {
        var result = SelectCharacterPayloadTestData.CreateComplete();
        var position = new CharacterPositionState(townId, areaId, x, 300, WalkedDirection);
        return result with
        {
            Character = result.Character with
            {
                Identity = result.Character.Identity with { CharacterId = identity.CharacterId },
                Position = position,
            },
            World = result.World with
            {
                Channel = result.World.Channel with
                {
                    Spawn = result.World.Channel.Spawn with
                    {
                        TownId = townId,
                        AreaId = areaId,
                        X = x,
                        Y = 300,
                        Direction = WalkedDirection,
                    },
                },
            },
        };
    }

    private static NetworkDispatchContext Dispatch() =>
        new(new NetworkConnectionContext(
            new NetworkConnectionId("one"), NetworkEndpointKind.Game, 10010));

    // The generation a connection is at once registered and authenticated, so that the session
    // can enter the world on it.
    private static SelectedSessionIdentity Identity { get; } = SelectedSessionIdentity.Create(
        new AccountId(1),
        new CharacterId(60),
        new NetworkConnectionId("one"),
        connectionGeneration: 2,
        listenerPort: 10010);

    private static SelectedSessionIdentity PeerIdentity(
        int characterId,
        string connection,
        int listenerPort = 10010) =>
        SelectedSessionIdentity.Create(
            new AccountId(characterId),
            new CharacterId(characterId),
            new NetworkConnectionId(connection),
            connectionGeneration: 2,
            listenerPort);

    private sealed class OneSession(SelectedSessionIdentity identity) : ISelectedSessionDomainService
    {
        // Test double: the current selection counts as being in the world, and
        // remembers which sessions were fenced.
        private readonly System.Collections.Concurrent.ConcurrentDictionary<
            Dfo.Server.Data.World.SelectedSessionIdentity, bool> testDoubleFences = new();
        void Dfo.Server.Abstractions.Sessions.ISelectedSessionDomainService.EnterWorld(
            Dfo.Server.Data.World.SelectedSessionIdentity session) { }
        bool Dfo.Server.Abstractions.Sessions.ISelectedSessionDomainService.Fence(
            Dfo.Server.Data.World.SelectedSessionIdentity session) =>
            ((Dfo.Server.Abstractions.Sessions.ISelectedSessionDomainService)this).Find(session.AccountId) == session
            && testDoubleFences.TryAdd(session, true) | true;
        Dfo.Server.Data.World.SelectedSessionStanding? Dfo.Server.Abstractions.Sessions.ISelectedSessionDomainService.StandingOf(
            Dfo.Server.Data.World.SelectedSessionIdentity session) =>
            ((Dfo.Server.Abstractions.Sessions.ISelectedSessionDomainService)this).Find(session.AccountId) == session
                ? new(Dfo.Server.Data.World.SelectedSessionPhase.InWorld, testDoubleFences.ContainsKey(session), false)
                : null;
        bool Dfo.Server.Abstractions.Sessions.ISelectedSessionDomainService.IsInWorld(
            Dfo.Server.Data.World.SelectedSessionIdentity session) =>
            ((Dfo.Server.Abstractions.Sessions.ISelectedSessionDomainService)this).StandingOf(session)
                is { Phase: Dfo.Server.Data.World.SelectedSessionPhase.InWorld };
        bool Dfo.Server.Abstractions.Sessions.ISelectedSessionDomainService.IsSelected(
            Dfo.Server.Data.World.SelectedSessionIdentity session) =>
            ((Dfo.Server.Abstractions.Sessions.ISelectedSessionDomainService)this).StandingOf(session) is { ConnectionRevoked: false };
        bool Dfo.Server.Abstractions.Sessions.ISelectedSessionDomainService.TryGetInWorld(
            Dfo.Server.Data.Characters.CharacterId characterId,
            [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Dfo.Server.Data.World.SelectedSessionIdentity? session)
        {
            session = ((Dfo.Server.Abstractions.Sessions.ISelectedSessionDomainService)this).FindByCharacter(characterId);
            if (session is not null && !((Dfo.Server.Abstractions.Sessions.ISelectedSessionDomainService)this).IsInWorld(session)) session = null;
            return session is not null;
        }
        bool Dfo.Server.Abstractions.Sessions.ISelectedSessionDomainService.TryGetInWorld(
            ushort wireUserId,
            [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Dfo.Server.Data.World.SelectedSessionIdentity? session)
        {
            session = ((Dfo.Server.Abstractions.Sessions.ISelectedSessionDomainService)this).FindByWireUserId(wireUserId);
            if (session is not null && !((Dfo.Server.Abstractions.Sessions.ISelectedSessionDomainService)this).IsInWorld(session)) session = null;
            return session is not null;
        }
        bool Dfo.Server.Abstractions.Sessions.ISelectedSessionDomainService.TryGetInWorld(
            Dfo.Server.Data.Networking.NetworkConnectionId connectionId,
            [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Dfo.Server.Data.World.SelectedSessionIdentity? session)
        {
            session = ((Dfo.Server.Abstractions.Sessions.ISelectedSessionDomainService)this).FindByConnection(connectionId);
            if (session is not null && !((Dfo.Server.Abstractions.Sessions.ISelectedSessionDomainService)this).IsInWorld(session)) session = null;
            return session is not null;
        }

        public SelectedSessionIdentity? FindByConnection(NetworkConnectionId connectionId) => identity;

        public SelectedSessionIdentity? FindByCharacter(CharacterId characterId) => identity;

        public SelectedSessionIdentity? Find(AccountId accountId) => identity;

        public SelectedSessionIdentity? FindByWireUserId(ushort wireUserId) => identity;

        public SelectedSessionIdentity? Select(SelectedSessionIdentity session) =>
            throw new NotSupportedException("This fixture only answers.");

        public bool ReleaseExact(SelectedSessionIdentity session) =>
            throw new NotSupportedException("This fixture only answers.");
    }

    /// <summary>
    /// The runtime session, which accepts a rewrite rather than refusing one.
    /// </summary>
    /// <remarks>
    /// Deliberately permissive. A fixture that threw here would fail a handler that wrote the
    /// position back into the snapshot for the wrong reason -- with a fixture's exception instead
    /// of a wrong coordinate -- and would say nothing about which position the handler used.
    /// </remarks>
    private sealed class OneRuntimeSession(SelectCharacterResult entry)
        : ILegacySessionSnapshotFixture
    {
        public SelectCharacterResult Current { get; private set; } = entry;

        public bool TryGet(
            SelectedSessionIdentity session,
            out SelectCharacterResult? result,
            out bool shouldPersistPosition)
        {
            result = this.Current;
            shouldPersistPosition = false;
            return true;
        }

        public SelectCharacterResult GetRequired(SelectedSessionIdentity session) => this.Current;

        public void ReplaceExact(SelectedSessionIdentity session, SelectCharacterResult result) =>
            this.Current = result;

        public void Publish(
            SelectedSessionIdentity session, SelectCharacterResult result, bool persist) =>
            throw new NotSupportedException("This fixture only answers.");

        public bool RemoveExact(SelectedSessionIdentity session) =>
            throw new NotSupportedException("This fixture only answers.");
    }

    private sealed class RecordingPersistence : ISelectedSessionPositionPersistence, ICharacterLocationDomainService
    {
        public CharacterPositionState? Saved { get; private set; }
        public bool Refuse { get; init; }
        public ValueTask<CharacterPositionState?> ReadAsync(AccountId account, CharacterId character, CancellationToken token) =>
            ValueTask.FromResult(Saved);

        public ValueTask PersistAsync(AccountId account, CharacterId character, CharacterPositionState position, CancellationToken token)
        {
            if (Refuse) throw new IOException("position write failed");
            Saved = position;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class OneChannel(bool transient = false) : IChannelEntryDomainService
    {
        public ValueTask<ChannelEntryIdentity> ResolveAsync(
            int listenerPort, CancellationToken cancellationToken) =>
            ValueTask.FromResult(
                new ChannelEntryIdentity(10, listenerPort, transient ? ChannelEntryKind.SaintHorn : ChannelEntryKind.General));

        public ValueTask<ChannelLoginEntry> ResolveLoginAsync(int port, CancellationToken ct) => throw new NotSupportedException();

        public ValueTask<ChannelAdmissionRefusal?> RefuseAsync(
            ChannelEntryIdentity channel, AccountId accountId, CharacterId characterId, int characterLevel,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException("Crossing an area does not re-admit anyone.");
    }

    /// <summary>Content that declares every area and a channel that serves every town.</summary>
    private sealed class EveryTownDeclared(bool allowEntry = true) : ITownMovementDomainService
    {
        public ValueTask<bool> DeclaresAreaAsync(
            int townId, int areaId, CancellationToken cancellationToken) =>
            ValueTask.FromResult(true);

        public ValueTask<bool> CanEnterTownAsync(
            ChannelEntryIdentity channel, int townId, CancellationToken cancellationToken) =>
            ValueTask.FromResult(allowEntry);

        public ValueTask<bool> SharesTownPresenceAsync(
            int townId, int areaId, CancellationToken cancellationToken) =>
            ValueTask.FromResult(areaId != 0);
    }

    /// <summary>
    /// What a real registration adapter registered, read from its outbox (an explicit delivery with its direct messages
    /// only, as before); every call goes to the real protocol sender over it, and an explicit delivery notes its place
    /// in <c>order</c> at its registration point (TASK-25). A CMD fails there, with the exception the old double threw.
    /// </summary>
    private sealed class RecordingSender : IGameMessageSender
    {
        private readonly RecordedOutbound outbound = new();
        private readonly List<string>? order;

        public RecordingSender(List<string>? order = null)
        {
            this.order = order;
            outbound.FailAny(message => outbound.ExplicitInFlight is null && message is IGameCmdMessage,
                () => new InvalidOperationException("Neither command answers on the CMD side."));
        }

        public List<IGameServerMessage> Sent => [.. outbound.CallMessages.Cast<IGameServerMessage>()];

        public ValueTask SendCmdAsync(
            NetworkConnectionId connectionId, IGameCmdMessage message,
            CancellationToken cancellationToken) =>
            outbound.Game.SendCmdAsync(connectionId, message, cancellationToken);

        public ValueTask SendNotiAsync(
            NetworkConnectionId connectionId, IGameNotiMessage message,
            CancellationToken cancellationToken) =>
            outbound.Game.SendNotiAsync(connectionId, message, cancellationToken);

        public async ValueTask SendExplicitAsync(
            NetworkConnectionId requiredDirectConnectionId,
            GameExplicitMessageDelivery delivery,
            CancellationToken cancellationToken)
        {
            await outbound.Game.SendExplicitAsync(requiredDirectConnectionId, delivery, cancellationToken);
            order?.Add("town-direct");
        }
    }

    private sealed class RecordingNotifications(List<string>? order = null) : Dfo.Server.Testing.ProjectionEventService
    {
        public List<(NotificationAudience Audience, object Notification)> Published { get; } = [];

        public override ValueTask<NotificationDelivery> ProjectAsync<TNotification>(
            NotificationAudience audience,
            TNotification notification,
            CancellationToken cancellationToken)
        {
            Published.Add((audience, notification));
            order?.Add($"notify:{notification.GetType().Name}");
            var attempts = audience is NotificationAudience.TheseSessions exact
                ? exact.Sessions.Select(session =>
                    new NotificationAttempt(session.CharacterId, NotificationOutcome.Registered))
                    .ToArray()
                : [];
            return ValueTask.FromResult(new NotificationDelivery(attempts));
        }
    }

    private sealed class RecordingPartyTownProjectionDelivery(List<string> order)
        : IPartyTownProjectionDelivery
    {
        public ValueTask RefreshMovedPartyAsync(
            SelectedSessionIdentity mover,
            Dfo.Server.Data.Parties.PartyDirectoryScope? previousScope,
            CancellationToken cancellationToken)
        {
            order.Add(
                $"party-move:{mover.CharacterId.Value}@{previousScope?.ChannelId}:"
                + $"{previousScope?.TownId}:{previousScope?.AreaId}");
            return ValueTask.CompletedTask;
        }

        public ValueTask RefreshObservedPartiesAsync(
            IReadOnlyList<SelectedSessionIdentity> recipients,
            CancellationToken cancellationToken)
        {
            order.Add(
                $"party:{string.Join(',', recipients.Select(value => value.CharacterId.Value))}");
            return ValueTask.CompletedTask;
        }
    }

    private sealed class NoopPartyTownProjectionDelivery : IPartyTownProjectionDelivery
    {
        public ValueTask RefreshMovedPartyAsync(
            SelectedSessionIdentity mover,
            Dfo.Server.Data.Parties.PartyDirectoryScope? previousScope,
            CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask RefreshObservedPartiesAsync(
            IReadOnlyList<SelectedSessionIdentity> recipients,
            CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }
}
