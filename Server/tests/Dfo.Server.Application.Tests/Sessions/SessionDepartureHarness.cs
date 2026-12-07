using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Reflection;
using Dfo.Server.Abstractions.Accounts;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Creatures;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Raids;
using Dfo.Server.Abstractions.Relations;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Application.Activities;
using Dfo.Server.Application.Characters;
using Dfo.Server.Application.Chat;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Execution.Outbox;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.Parties;
using Dfo.Server.Application.Sessions;
using Dfo.Server.Application.Tests.Characters;
using Dfo.Server.Application.Tests.Sessions.Lifecycle;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Application.Users;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Chat;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.Parties;
using Dfo.Server.Data.Raids;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.AccountRoster;
using Dfo.Server.Protocol.Game.Party;
using Dfo.Server.Protocol.Game.ReturnToSelection;
using Dfo.Server.Protocol.Game.SelectCharacter;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Protocol.Tests.Outbox;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dfo.Server.Application.Tests.Sessions;

/// <summary>
/// A world in which a selected session leaves through one of its three production entries -- the disconnect
/// observer, return to selection, or a selection that replaces it -- with the real departure behind each.
/// </summary>
/// <remarks>
/// <para>
/// The domain services a departure touches are the real ones over one transaction scope and one selected-session
/// directory. Frames go through the real registration adapters, outbox, ordered groups and outbound sender
/// (<see cref="XoDelivery"/>), so what a case reads is the order, audience and delivery class each entry
/// registered. Only what has no in-memory implementation is a recording stand-in: position storage, the two
/// towers and the duel room.
/// </para>
/// <para>
/// <see cref="ComposeDeparture"/> is the one place the departure mechanism is assembled; the entries are built
/// over whatever it returns. Replacing the mechanism changes that method and the entry constructions here, not
/// the cases.
/// </para>
/// </remarks>
internal sealed partial class SessionDepartureHarness : IAsyncDisposable
{
    /// <summary>The account whose selections the selection entry makes.</summary>
    public static readonly AccountId SelectingAccount = new(501);

    /// <summary>The character the selection entry selects.</summary>
    public static readonly CharacterId SelectedCharacter = new(501);

    private const ushort RosterIndex = 3;

    private readonly Dictionary<NetworkConnectionId, NetworkConnectionContext> contexts = [];
    private readonly Dictionary<CharacterId, IReadOnlyList<GuildRosterEntry>> guildRosters = [];
    private readonly Dictionary<SelectedSessionIdentity, AntonRaidRecruitmentChange> raidDepartures = [];

    private SessionDepartureHarness()
    {
        // Absent, as a world without creatures has them; only the calls that begin or end a session's creatures are
        // kept, so that a departure's hand-over to them can be read back.
        Creatures = TestRequired.Absent<ICreatureRuntimeDomainService>((method, args) =>
        {
            if (method.Name is nameof(ICreatureRuntimeDomainService.Enter) or nameof(ICreatureRuntimeDomainService.LeaveAsync)
                or nameof(ICreatureRuntimeDomainService.DiscardExact))
                CreatureCalls.Add((method.Name, (SelectedSessionIdentity)args![0]!));
            return null;
        });
        Xo = new XoDelivery();
        Scope = new DomainTransactionScope(NullLogger<DomainTransaction>.Instance,
            Xo.Services.GetRequiredService<GameplayOutboxes>());
        State = new OnlineStateRegistry(Scope);
        Sessions = new SelectedSessionDomainService(State);
        Users = new OnlineUserDomainService(State);
        Runtime = new OnlineCharacterRuntimeDomainService(TimeProvider.System, Locations);
        Activities = new CharacterActivityStore(Scope, Sessions);
        Stores = new ExpertStoreDomainService(Scope, Activities);
        Containers = new CharacterContainerDomainService(Scope);
        // The protocol's projection over the party service, as the host registers it: it gives a cleared party
        // the client number its notifications carry.
        var parties = TestParties.Create(Locations);
        Parties = new PartyClientProjectionService(parties, new PartyClientIdRegistry());
        Runs = TestParties.Runs(Scope, Parties, activities: Activities, membership: parties);
        Positions = new RecordingPositions(Scope);
        Projections = new ResolvingProjections(Xo.Network, Sessions);
        IllusionTower = TowerStandIn.Create<IIllusionTowerDomainService>(Scope,
            (run, _) => ValueTask.FromResult(new TowerActionResult(true, (IllusionTowerSnapshot)run)));
        BossTower = TowerStandIn.Create<IBossTowerDomainService>(Scope,
            (run, _) => ValueTask.FromResult(new BossTowerActionResult(true, (BossTowerSnapshot)run)));
        PvpRooms = PvpRoomStandIn.Create(Scope);
        Guilds = TestRequired.Absent<IGuildMembershipQueryDomainService>((method, args) =>
            method.Name == nameof(IGuildMembershipQueryDomainService.ReadRosterEntriesAsync)
                ? ValueTask.FromResult(guildRosters.GetValueOrDefault((CharacterId)args![0]!) ?? [])
                : null);
        // Only the leaver's raid recruitment changes when it goes; it changes once.
        Raids = TestRequired.Absent<IAntonRaidDomainService>((method, args) =>
            method.Name == nameof(IAntonRaidDomainService.Disconnected)
                && raidDepartures.Remove((SelectedSessionIdentity)args![0]!, out var change) ? change : null);
        Units = new CommandWorkUnits(Scope, new SelectedSessionSafety(Users, Sessions, Creatures, Xo.Closer,
            NullLogger<SelectedSessionSafety>.Instance));
    }

    public XoDelivery Xo { get; }
    public DomainTransactionScope Scope { get; }
    public OnlineStateRegistry State { get; }
    public SelectedSessionDomainService Sessions { get; }
    public OnlineUserDomainService Users { get; }
    public OnlineCharacterLocationDomainService Locations { get; } = new();
    public OnlineCharacterRuntimeDomainService Runtime { get; }
    public ExpertStoreDomainService Stores { get; }
    public PvpLobbyDomainService Lobby { get; } = new();
    public CharacterContainerDomainService Containers { get; }
    public CharacterActivityStore Activities { get; }
    public IPartyService Parties { get; }
    public IDungeonRunDomainService Runs { get; }
    public ChatConversationDomainService Conversations { get; } = new();
    public DepartureRelations Relations { get; } = new();
    public RecordingPositions Positions { get; }

    /// <summary>What every entry projected, and the frames it registered for each resolved recipient.</summary>
    public ResolvingProjections Projections { get; }
    public IIllusionTowerDomainService IllusionTower { get; }
    public IBossTowerDomainService BossTower { get; }
    public IPvpRoomDomainService PvpRooms { get; }
    public DepartureSinks Sinks { get; } = new();
    public PartyProjectionStreamRegistry ProjectionState { get; } = new();
    public IGuildMembershipQueryDomainService Guilds { get; }
    public IAntonRaidDomainService Raids { get; }
    public ICreatureRuntimeDomainService Creatures { get; }

    /// <summary>Every <c>Enter</c>, <c>LeaveAsync</c> and <c>DiscardExact</c> the creature runtime was asked, in order.</summary>
    public List<(string Call, SelectedSessionIdentity Session)> CreatureCalls { get; } = [];
    public StubChannelEntryPolicy Channels { get; } = new();
    public ICommandWorkUnits Units { get; }

    /// <summary>The occupancies a departure ends besides the fixed steps; absent unless a test supplies one.</summary>
    public SessionDepartureOccupancies Occupancies { get; } = new();

    /// <summary>What the selection entry prepares: the selected character, on the general channel.</summary>
    public SelectCharacterResult Result { get; private set; } = null!;

    /// <summary>The town area the selected character spawns in, where the leaving sessions stand too.</summary>
    public TownAreaKey Area { get; private set; }

    /// <summary>Another area of the same town, where people stand who are not the leaver's town peers.</summary>
    public TownAreaKey Elsewhere { get; private set; }

    public static int ListenerPort => StubChannelEntryPolicy.GeneralChannel.ListenerPort;

    public static async Task<SessionDepartureHarness> CreateAsync()
    {
        var harness = new SessionDepartureHarness();
        await harness.RunAsync(async () =>
            harness.Result = await CharacterEntryInventoryTests.CreateLifecycleResultAsync(
                SelectingAccount, SelectedCharacter.Value, RosterIndex));
        var spawn = harness.Result.World.Channel.Spawn;
        harness.Area = new TownAreaKey(harness.Result.World.Channel.ChannelId, spawn.TownId, spawn.AreaId);
        harness.Elsewhere = new TownAreaKey(harness.Area.ChannelId, spawn.TownId, unchecked((byte)(spawn.AreaId + 1)));
        return harness;
    }

    /// <summary>The departure mechanism every entry is built over; the only place it is assembled.</summary>
    /// <remarks>
    /// The session departure behind its command capability: every production participant over this world's services,
    /// and the one notice delivery over its outbox, ordering, projections and party projection state
    /// (<see cref="SessionDepartureComposition"/>).
    /// </remarks>
    public ICommandSessionDeparture ComposeDeparture() => this.ComposeSessionDeparture();

    /// <summary>The body as one job on the executor that hands its outbox to the recorded sender.</summary>
    public Task RunAsync(Func<Task> body) => TestGameplay.RunAsync(Xo.Services, body);

    /// <summary>The body as one synchronous job on the same executor.</summary>
    public Task RunAsync(Action body) => RunAsync(() =>
    {
        body();
        return Task.CompletedTask;
    });

    // ---- the world -------------------------------------------------------------------------------------------

    /// <summary>Registers and authenticates a game connection for the account, once.</summary>
    public NetworkConnectionContext Connect(string connection, AccountId account)
    {
        var id = new NetworkConnectionId(connection);
        if (contexts.TryGetValue(id, out var known)) return known;
        var context = new NetworkConnectionContext(id, NetworkEndpointKind.Game, ListenerPort);
        var online = State.RegisterConnection(context);
        State.Authenticate(online.OnlineUserId, account);
        Xo.Connect(context);
        contexts[id] = context;
        return context;
    }

    public NetworkConnectionContext ConnectionOf(SelectedSessionIdentity session) => contexts[session.ConnectionId];

    /// <summary>Selects the character on the connection, enters it into the world and stands it in <paramref name="area"/>.</summary>
    public SelectedSessionIdentity Enter(AccountId account, CharacterId character, string connection, TownAreaKey area)
    {
        var context = Connect(connection, account);
        Assert.True(State.TryGetByConnection(context.ConnectionId, out var user));
        var session = SelectedSessionIdentity.Create(account, character, context.ConnectionId, user!.Generation, ListenerPort);
        Assert.Null(Sessions.Select(session));
        Sessions.EnterWorld(session);
        Runtime.Begin(session, area, new CharacterPositionState(area.TownId, area.AreaId, 120, 240, 0), true, 100);
        return session;
    }

    public SelectedSessionIdentity Enter(int id, string connection, TownAreaKey area) =>
        Enter(new AccountId(id), new CharacterId(id), connection, area);

    /// <summary>
    /// Everything a leaving session can hold that its departure releases and announces, around
    /// <paramref name="leaver"/>, which must stand in <see cref="Area"/>.
    /// </summary>
    public Surroundings Surround(SelectedSessionIdentity leaver)
    {
        var peer = Enter(11, "Game:peer", Area);
        var visitor = Enter(12, "Game:visitor", Elsewhere);
        var partyMember = Enter(13, "Game:party", Elsewhere);
        var partner = Enter(14, "Game:conversation", Elsewhere);
        var friend = Enter(15, "Game:friend", Elsewhere);
        var recent = Enter(16, "Game:recent", Elsewhere);
        var guildMate = Enter(17, "Game:guild", Elsewhere);
        var raidMate = Enter(18, "Game:raid", Elsewhere);

        var store = Assert.IsType<ExpertStoreSnapshot>(Stores.TryOpen(leaver, Area,
            new ExpertStorePlacement(ExpertStoreKind.DisjointMachine, [], 0, 0, 0, 0)));
        Assert.True(Stores.Enter(visitor, store));

        Assert.True(Parties.RequestInvite(PartySnapshot(leaver), PartySnapshot(partyMember),
            new PartyInviteDisplayState(0, 0, 0, 0)).Succeeded);
        Assert.True(Parties.AcceptInvite(PartySnapshot(partyMember), PartySnapshot(leaver)).Succeeded);

        var conversation = Assert.IsType<ChatConversation>(Conversations.Open(
            new ChatConversationMember(leaver, "leaver"u8.ToArray()), new ChatConversationMember(partner, "partner"u8.ToArray())));

        Relations.Named(leaver.CharacterId, "leaver")
            .Keep(friend.CharacterId, leaver.CharacterId, CharacterRelationKind.Friend)
            .Keep(recent.CharacterId, leaver.CharacterId, CharacterRelationKind.RecentPartner);
        guildRosters[leaver.CharacterId] =
        [
            new(new(new(5), leaver.CharacterId, true, DateTimeOffset.UnixEpoch), leaver.AccountId, "leaver"u8.ToArray(), 30, 0, 0),
            new(new(new(5), guildMate.CharacterId, false, DateTimeOffset.UnixEpoch), guildMate.AccountId, "mate"u8.ToArray(), 30, 0, 0),
        ];

        raidDepartures[leaver] = new AntonRaidRecruitmentChange(7, null, [], [raidMate]);
        Lobby.MarkReady(new PvpLobbyParticipant(leaver.CharacterId, ListenerPort, leaver));
        PvpRoomStandIn.Seat(PvpRooms, leaver);
        TowerStandIn.Seat(IllusionTower, new IllusionTowerSnapshot(Guid.NewGuid(), 11001,
            [new TowerMember(leaver, 0, true, false)], TowerRoom, [], null, DateTimeOffset.UnixEpoch));
        TowerStandIn.Seat(BossTower, new BossTowerSnapshot(Guid.NewGuid(), 11012,
            [new TowerMember(leaver, 0, true, false)], TowerRoom, [], null, DateTimeOffset.UnixEpoch));
        Containers.Register(leaver.CharacterId, new EmptyBag());

        return new Surroundings(leaver, store, peer, visitor, partyMember, raidMate, partner, conversation.Id, friend, recent,
            guildMate);
    }

    private static readonly TowerRoomSnapshot TowerRoom =
        new(1, 1, 0, 7, TowerRoomPhase.Fighting, [], [], ImmutableHashSet<CharacterId>.Empty);

    private PartyCharacterSnapshot PartySnapshot(SelectedSessionIdentity session) =>
        new(session.AccountId, session.CharacterId, session.WireUserId,
            new PartyDirectoryScope(Area.ChannelId, Area.TownId, Area.AreaId));

    // ---- the three entries ------------------------------------------------------------------------------------

    /// <summary>The transport of <paramref name="session"/>'s connection closed: the disconnect observer runs.</summary>
    public Task DisconnectAsync(SelectedSessionIdentity session) => DisconnectAsync(ConnectionOf(session));

    /// <summary>
    /// The transport of <paramref name="connection"/> closed: the disconnect observer runs for whatever the connection
    /// holds by then, which may be no selected session at all.
    /// </summary>
    public Task DisconnectAsync(NetworkConnectionContext connection)
    {
        return RunAsync(async () =>
        {
            var departure = ComposeDeparture();
            var observer = ProtocolAlgorithmFixture.Create<OnlineUserConnectionObserver>(Users, Sessions,
                departure, Channels, new StubServerConfigService(), Xo.Game,
                ProtocolAlgorithmFixture.Decorate(ProtocolAlgorithmFixture.Default<IClientSettingsDomainService>(),
                    (method, _) => method.Name == nameof(IClientSettingsDomainService.ForgetConnection) ? (true, null) : (false, null)));
            await observer.DisconnectedAsync(connection, CancellationToken.None);
        });
    }

    /// <summary>The client on <paramref name="session"/>'s connection asks to go back to character selection.</summary>
    public Task ReturnToSelectionAsync(SelectedSessionIdentity session)
    {
        var connection = ConnectionOf(session);
        return RunAsync(async () =>
        {
            var departure = ComposeDeparture();
            var roster = ProtocolAlgorithmFixture.Decorate(ProtocolAlgorithmFixture.Default<ICharacterRosterDomainService>(),
                (method, _) => method.Name == nameof(ICharacterRosterDomainService.GetAccountRosterWithAppearanceAsync)
                    ? (true, ValueTask.FromResult(new AccountCharacterRoster(session.AccountId, 24, []))) : (false, null));
            var handler = ProtocolAlgorithmFixture.Create<GameReturnToSelectionCommandHandler>(Users, Sessions, roster,
                departure, Units, Xo.Game, Xo.Closer);
            var input = new ReturnToSelectionRequest(GameMessageMetadata.Empty);
            var dispatch = new NetworkDispatchContext(connection);
            await HandleAsync(dispatch, input, typeof(GameReturnToSelectionCommand), handler.GetType(), async context =>
                await handler.HandleAsync(context, new GameReturnToSelectionCommand(dispatch, input), CancellationToken.None));
        });
    }

    /// <summary>
    /// The client on <paramref name="connection"/> selects <see cref="SelectedCharacter"/> for
    /// <see cref="SelectingAccount"/>; whatever that account had selected before is replaced.
    /// </summary>
    /// <remarks>
    /// The whole selection command runs. Its preparation, inventory, quest and pet stages and the entry batch are
    /// fixed answers; the session entry, the town it publishes into and the relations it announces to are real.
    /// With <paramref name="failSelection"/>, the directory selects the new session but reports that another one was
    /// selected meanwhile, which fails the unit that selects it after any previous session has already left.
    /// <paramref name="entry"/> turns on the entry's conditional branches (<see cref="SessionEntryOptions"/>); without
    /// it the selection is the plain one on the general channel. Every domain write the stand-ins answer is recorded,
    /// in call order, in <see cref="EntryLedger"/>.
    /// </remarks>
    public Task SelectAsync(NetworkConnectionContext connection, bool failSelection = false,
        SessionEntryOptions? entry = null) => RunAsync(async () =>
    {
        entryOptions = entry ?? SessionEntryOptions.Plain;
        var departure = ComposeDeparture();
        ISelectedSessionDomainService sessions = failSelection
            ? ProtocolAlgorithmFixture.Decorate<ISelectedSessionDomainService>(Sessions, (method, args) =>
                method.Name == nameof(ISelectedSessionDomainService.Select)
                    ? (true, Sessions.Select((SelectedSessionIdentity)args[0]!) ?? (SelectedSessionIdentity)args[0]!)
                    : (false, null))
            : Sessions;
        var options = entry ?? SessionEntryOptions.Plain;
        var result = Shape(Result, options);
        var handler = ProtocolAlgorithmFixture.Create<GameSelectCharacterCommandHandler>(
        [
            Users, Sessions, Channels, Xo.Game, Projections, Xo.Closer, departure, Units, Scope,
            new FixedPreparation(result, EntryLedger), options.Spawn ?? new FixedSpawn(options.DurableEntryWrites ? Positions : null),
            .. SelectionPreparationWrites.Absent(),
            options.Inventory ?? new FixedEntryInventory(RecordWrite, options.RefillCommits, options.DurableEntryWrites ? Containers : null),
            options.RealEntryBatch ? ProtocolAlgorithmFixture.EntryBody() : new FixedEntryBody(),
            RecordingSessionEntry(new SelectCharacterSessionEntryService(Sessions, new FixedCurrentViews(result), Locations,
                Lobby, RoomsWithoutLobbyList(), Runtime, Creatures)),
            new RecordingQuests(RecordWrite, options.QuestChange), new RecordingPets(EntryLedger, options.PetRevival),
            new NoExpiredItems(EntryLedger),
            Recording<IQuestHelperPuppetDomainService>(nameof(IQuestHelperPuppetDomainService.EnsureDailyAsync), "puppets",
                ValueTask.FromResult(false)),
            Recording<IMarriageHousingDomainService>(nameof(IMarriageHousingDomainService.InitializeAsync), "housing",
                ValueTask.CompletedTask),
            Answering<IItemUsageDomainService>(nameof(IItemUsageDomainService.GetSnapshotAtAsync),
                ValueTask.FromResult<IReadOnlyList<ItemUsageState>>([])),
            Answering<IHotDealDomainService>(nameof(IHotDealDomainService.CanUseNativePanel), false),
            Recording<IClientSettingsDomainService>(nameof(IClientSettingsDomainService.ActivateHotkeyProfile), "hotkeys", true),
            Parties, ProjectionState, Locations, Runtime, Relations, PvpRooms, Guilds,
            .. EntryStandIns(options),
            options.TailFrames ? SelectCharacterDeliveryOptions.Everything : SelectCharacterDeliveryOptions.ReferenceSequence,
            sessions,
        ]);
        var input = new SelectCharacterRequest(GameMessageMetadata.Empty, RosterIndex);
        var dispatch = new NetworkDispatchContext(connection);
        await HandleAsync(dispatch, input, typeof(GameSelectCharacterCommand), handler.GetType(), async context =>
            await handler.HandleAsync(context, new GameSelectCharacterCommand(dispatch, input), CancellationToken.None));
    });

    private static async Task HandleAsync(NetworkDispatchContext dispatch, IClientNetworkMessage input, Type command,
        Type handler, Func<CommandExecutionContext, Task> handle)
    {
        // The dispatcher grants these two commands the selected-session lifecycle capability.
        var request = new CommandRequestContext.ProtocolNonEffect(dispatch, input,
            new ProtocolFrameMetadata.Game(GameMessageMetadata.Empty), () => true)
        { SessionDeparture = CommandSessionDepartureCapability.SelectedSessionLifecycle };
        try { await handle(new CommandExecutionContext(Guid.NewGuid(), command, handler) { Request = request }); }
        finally
        {
            await request.DrainOperationsAsync();
            request.Close();
        }
    }

    private static T Answering<T>(string name, object result) where T : class =>
        ProtocolAlgorithmFixture.Decorate(ProtocolAlgorithmFixture.Default<T>(), (method, _) =>
            method.Name == name ? (true, result) : (false, null));

    public async ValueTask DisposeAsync() => await Xo.DisposeAsync();

    // ---- recording stand-ins -----------------------------------------------------------------------------------

    /// <summary>
    /// Immediate projections the way the notification bus makes them: every recipient session gets one message naming
    /// the notification, each its own batch registered in the current job and ordered group.
    /// </summary>
    /// <remarks>
    /// Unlike <see cref="XoProjections"/>, an audience of characters is resolved too, to the session each character
    /// has in the world, as the bus's audience resolver does. Without that, the stages addressed by character would
    /// register nothing, and whether they stay inside the departure's ordered group could not be seen.
    /// </remarks>
    internal sealed class ResolvingProjections(INetworkMessageSender sender, ISelectedSessionDomainService sessions)
        : ProjectionEventService
    {
        public ConcurrentQueue<(NotificationAudience Audience, object Notification)> Published { get; } = new();

        public override async ValueTask<NotificationDelivery> ProjectAsync<TNotification>(
            NotificationAudience audience, TNotification notification, CancellationToken cancellationToken = default)
        {
            Published.Enqueue((audience, notification));
            IReadOnlyList<SelectedSessionIdentity> recipients = audience switch
            {
                NotificationAudience.TheseSessions exact => exact.Sessions,
                NotificationAudience.TheseCharacters characters =>
                [
                    .. characters.CharacterIds.Select(character =>
                        sessions.TryGetInWorld(character, out var session) ? session : null).OfType<SelectedSessionIdentity>(),
                ],
                _ => [],
            };
            var attempts = new List<NotificationAttempt>();
            foreach (var session in recipients)
            {
                await sender.SendAsync(session.ConnectionId, new XoProjected(typeof(TNotification).Name), cancellationToken);
                attempts.Add(new NotificationAttempt(session.CharacterId, NotificationOutcome.Registered));
            }
            return new NotificationDelivery(attempts);
        }
    }

    /// <summary>Stores a position inside the transaction it is asked in, and records what that transaction decided.</summary>
    internal sealed class RecordingPositions(IDomainTransactionAccessor transactions) : ISelectedSessionPositionPersistence
    {
        public List<(CharacterId Character, CharacterPositionState Position)> Committed { get; } = [];
        public List<CharacterId> RolledBack { get; } = [];

        /// <summary>When set, a store is written and then refused with this, so its transaction rolls back.</summary>
        public Exception? Refusal { get; set; }

        public ValueTask PersistAsync(AccountId accountId, CharacterId characterId, CharacterPositionState position,
            CancellationToken cancellationToken)
        {
            var transaction = transactions.Current
                ?? throw new InvalidOperationException("A position is stored inside a domain transaction.");
            _ = transaction.Enlist(new object(), () => new Write(this, characterId, position));
            return Refusal is { } refusal ? ValueTask.FromException(refusal) : ValueTask.CompletedTask;
        }

        private sealed class Write(RecordingPositions owner, CharacterId character, CharacterPositionState position)
            : ITransactionParticipant
        {
            public bool CommitCanFail => false;
            public ValueTask PrepareAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

            public ValueTask CommitAsync(CancellationToken cancellationToken)
            {
                owner.Committed.Add((character, position));
                return ValueTask.CompletedTask;
            }

            public ValueTask RollbackAsync(CancellationToken cancellationToken)
            {
                owner.RolledBack.Add(character);
                return ValueTask.CompletedTask;
            }
        }
    }

    /// <summary>One departure a tower or a duel room was asked to make.</summary>
    internal sealed record Leave(SelectedSessionIdentity Session, bool Disconnected, bool InTransaction);

    /// <summary>
    /// A tower engine holding one run: it is found for the run's members until one of them leaves, and the leave
    /// reports the run changed. Every other question is outside a departure and refused.
    /// </summary>
    public class TowerStandIn : DispatchProxy
    {
        private ITowerRunSnapshot? run;
        private IDomainTransactionAccessor scope = null!;
        private Func<ITowerRunSnapshot, bool, object> leave = null!;

        public List<Leave> Leaves { get; } = [];

        internal static T Create<T>(IDomainTransactionAccessor scope, Func<ITowerRunSnapshot, bool, object> leave)
            where T : class
        {
            var tower = DispatchProxy.Create<T, TowerStandIn>();
            var state = (TowerStandIn)(object)tower;
            state.scope = scope;
            state.leave = leave;
            return tower;
        }

        internal static void Seat(object tower, ITowerRunSnapshot run) => ((TowerStandIn)tower).run = run;

        internal static IReadOnlyList<Leave> LeavesOf(object tower) => ((TowerStandIn)tower).Leaves;

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            switch (method!.Name)
            {
                case "Find":
                    return run is { } held && held.Members.Any(member => member.Session == (SelectedSessionIdentity)args![0]!)
                        ? held : null;
                case "LeaveAsync":
                    var context = (TowerActionContext)args![0]!;
                    ((IEffectFootprintRecorder)args[2]!).DemandActive(context.Session);
                    Leaves.Add(new Leave(context.Session, (bool)args[1]!, scope.Current is not null));
                    var left = run!;
                    run = null;
                    return leave(left, (bool)args[1]!);
                default:
                    throw new NotSupportedException($"A departure does not ask a tower {method.Name}.");
            }
        }
    }

    /// <summary>
    /// A duel room with the leaver in its first seat. The leaver's departure empties it; every other room
    /// operation is outside a departure and refused.
    /// </summary>
    public class PvpRoomStandIn : DispatchProxy
    {
        private PvpRoomSnapshot? room;
        private IDomainTransactionAccessor scope = null!;

        public List<(Leave Leave, PvpDepartureReason Reason)> Departures { get; } = [];

        internal static IPvpRoomDomainService Create(IDomainTransactionAccessor scope)
        {
            var rooms = DispatchProxy.Create<IPvpRoomDomainService, PvpRoomStandIn>();
            ((PvpRoomStandIn)(object)rooms).scope = scope;
            return rooms;
        }

        internal static void Seat(IPvpRoomDomainService rooms, SelectedSessionIdentity session)
        {
            var seats = Enumerable.Repeat(PvpSeat.OpenSeat, PvpRoomSnapshot.SeatCount).ToImmutableArray()
                .SetItem(0, new PvpSeat.Taken(session, PvpTeam.First, false));
            ((PvpRoomStandIn)(object)rooms).room = new PvpRoomSnapshot(PvpRoomId.New(), 1,
                StubChannelEntryPolicy.GeneralChannel, 0, [0x41], false, 0, PvpBattleMode.Individual, 0, seats,
                PvpRoomPhase.Waiting, 1, PvpRoomOrigin.PlayerCreated, null);
        }

        internal static IReadOnlyList<(Leave Leave, PvpDepartureReason Reason)> DeparturesOf(IPvpRoomDomainService rooms) =>
            ((PvpRoomStandIn)(object)rooms).Departures;

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            switch (method!.Name)
            {
                case nameof(IPvpRoomDomainService.FindSeated):
                    return room is { } held && held.SeatOf((CharacterId)args![0]!) is not null ? held : null;
                case nameof(IPvpRoomDomainService.DepartAsync):
                    var session = (SelectedSessionIdentity)args![0]!;
                    Departures.Add((new Leave(session, true, scope.Current is not null), (PvpDepartureReason)args[1]!));
                    var before = room;
                    room = null;
                    return ValueTask.FromResult<PvpRoomOutcome>(new PvpRoomOutcome.Changed(
                        PvpRoomChangeKind.Left, before, null, [], new NoTownMoves()));
                default:
                    throw new NotSupportedException($"A departure does not ask a duel room {method.Name}.");
            }
        }
    }

    private sealed class NoTownMoves : IPvpTownMoves
    {
        public bool Applied => true;
        public IReadOnlyList<TownDepartureResult> Departures => [];
        public IReadOnlyList<TownReturnAdmission> Returns => [];
    }

    /// <summary>What reached the tower and duel departure sinks.</summary>
    internal sealed class DepartureSinks : IIllusionTowerDepartureSink, IBossTowerDepartureSink, IPvpRoomDepartureSink
    {
        public List<TowerActionResult> Illusion { get; } = [];
        public List<BossTowerActionResult> Boss { get; } = [];
        public List<PvpRoomOutcome.Changed> Pvp { get; } = [];

        public ValueTask DepartedAsync(TowerActionResult action, CancellationToken cancellationToken)
        {
            Illusion.Add(action);
            return ValueTask.CompletedTask;
        }

        public ValueTask DepartedAsync(BossTowerActionResult action, CancellationToken ct)
        {
            Boss.Add(action);
            return ValueTask.CompletedTask;
        }

        public ValueTask DepartedAsync(PvpRoomOutcome.Changed departure, PvpSettlementOutcome? settled,
            CancellationToken cancellationToken)
        {
            Pvp.Add(departure);
            return ValueTask.CompletedTask;
        }
    }

    /// <summary>Who keeps whom, by relation kind, and the names they are known by.</summary>
    internal sealed class DepartureRelations : ICharacterRelationQueryDomainService, ICharacterIdentityQueryDomainService
    {
        private readonly Dictionary<(CharacterId Target, CharacterRelationKind Kind), List<CharacterId>> observers = [];
        private readonly Dictionary<CharacterId, CharacterPublicIdentity> names = [];

        public DepartureRelations Named(CharacterId character, string name)
        {
            names[character] = new(character, System.Text.Encoding.UTF8.GetBytes(name), 30, 12, 0);
            return this;
        }

        /// <summary><paramref name="observer"/> keeps <paramref name="target"/> under <paramref name="kind"/>.</summary>
        public DepartureRelations Keep(CharacterId observer, CharacterId target, CharacterRelationKind kind)
        {
            if (!observers.TryGetValue((target, kind), out var list)) observers[(target, kind)] = list = [];
            list.Add(observer);
            return this;
        }

        public ValueTask<IReadOnlyList<CharacterId>> ObserversOfAsync(CharacterId target, CharacterRelationKind kind,
            CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<CharacterId>>(observers.TryGetValue((target, kind), out var list) ? [.. list] : []);

        /// <summary>The selected character's own lists are empty; only who keeps it matters to a departure.</summary>
        public ValueTask<IReadOnlyList<CharacterRelation>> ListAsync(CharacterId owner, CharacterRelationKind kind,
            CancellationToken cancellationToken) => ValueTask.FromResult<IReadOnlyList<CharacterRelation>>([]);

        public ValueTask<IReadOnlyDictionary<CharacterId, CharacterPublicIdentity>> ReadAsync(
            IReadOnlyCollection<CharacterId> characters, CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyDictionary<CharacterId, CharacterPublicIdentity>>(
                names.Where(entry => characters.Contains(entry.Key)).ToDictionary());

        public ValueTask<bool> ExistsAsync(CharacterId owner, CharacterId target, CharacterRelationKind kind,
            CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<CharacterPublicIdentity?> FindByNameAsync(byte[] name, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    /// <summary>A registered container, so that clearing the character's containers is observable.</summary>
    private sealed class EmptyBag : IItemContainer
    {
        public ContainerId Id => new("departure-bag");
        public InventoryContainerType Type => InventoryContainerType.Main;
        public ContainerShape Shape => new(Type, 56);
        public bool IsRemovable => false;
        public ValueTask<IReadOnlyList<ItemReference>> GetAllAsync(CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<ItemReference>>([]);
        public ValueTask<ItemReference?> GetAsync(int slotIndex, CancellationToken cancellationToken) => throw new NotSupportedException();
        public ValueTask<ItemReference> PutAsync(int slotIndex, ItemRecord record, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<ItemRecord> TakeAsync(ItemReference reference, int? count, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<ItemReference> UpdateAsync(ItemReference reference, Func<ItemSnapshot, ItemSnapshot> change, CancellationToken ct) =>
            throw new NotSupportedException();
        public ValueTask FlushAsync(CancellationToken ct) => ValueTask.CompletedTask;
    }

    // ---- the selection's fixed stages -------------------------------------------------------------------------

    /// <remarks>
    /// The writes the preparation made before its snapshot are participants of their own now; they stand absent here,
    /// as the whole preparation stood fixed before, so the ledger's <c>prepare</c> still marks the one read.
    /// </remarks>
    private sealed class FixedPreparation(SelectCharacterResult result, List<string> ledger) : ISelectCharacterPreparationDomainService
    {
        public ValueTask<ActiveCharacterState> PreflightAsync(AccountId accountId, ushort rosterIndex,
            Dfo.Server.Data.Channel.ChannelEntryIdentity channel, CancellationToken cancellationToken) =>
            ValueTask.FromResult(result.Character);

        public ValueTask<SelectCharacterResult> ReadSnapshotAsync(ActiveCharacterState selected, AccountId accountId,
            Dfo.Server.Data.Channel.ChannelEntryIdentity channel, CancellationToken cancellationToken)
        {
            ledger.Add("prepare");
            return ValueTask.FromResult(result);
        }
    }

    /// <param name="spawns">
    /// When given, the spawn is stored there inside the entry's transaction, as the production spawn placement stores
    /// it on a channel that keeps positions; otherwise it is only stamped.
    /// </param>
    private sealed class FixedSpawn(ISelectedSessionPositionPersistence? spawns) : ISelectCharacterSpawnDomainService
    {
        /// <summary>Stamps the spawn, and stores it only when told to: most cases do not observe the arrival's own position.</summary>
        public async ValueTask<SelectCharacterResult> PlaceAtSpawnAsync(SelectedSessionIdentity session, SelectCharacterResult prepared,
            CancellationToken cancellationToken)
        {
            var placed = AtSpawn(prepared);
            if (spawns is not null)
                await spawns.PersistAsync(session.AccountId, session.CharacterId, placed.Character.Position, cancellationToken);
            return placed;
        }
    }

    /// <summary>The prepared entry standing at its channel's spawn, as the preparation places it.</summary>
    private static SelectCharacterResult AtSpawn(SelectCharacterResult prepared)
    {
        var spawn = prepared.World.Channel.Spawn;
        return prepared with
        {
            Character = prepared.Character with
            {
                Position = new CharacterPositionState(spawn.TownId, spawn.AreaId, spawn.X, spawn.Y, spawn.Direction),
            },
        };
    }

    /// <summary>The daily refill, which tops the character up by <see cref="RefillCommit"/> when told to.</summary>
    /// <param name="binds">
    /// When given, the lease binds the character's container there, rebinding from scratch, as the production lease
    /// binds the containers its items live in; otherwise it binds nothing.
    /// </param>
    private sealed class FixedEntryInventory(Action<string> record, bool commits, ICharacterContainerDomainService? binds = null)
        : ISelectCharacterEntryInventoryDomainService
    {
        public ValueTask<SelectCharacterResult> PrepareLeaseAsync(SelectedSessionIdentity session, SelectCharacterResult result,
            CancellationToken cancellationToken)
        {
            if (binds is not null)
            {
                binds.Clear(session.CharacterId);
                binds.Register(session.CharacterId, new EmptyBag());
            }
            return ValueTask.FromResult(result);
        }

        public ValueTask<EntryInventoryPreparation> ApplyDailyRefillAsync(SelectedSessionIdentity session,
            SelectCharacterResult result, CancellationToken cancellationToken)
        {
            record("refill");
            return ValueTask.FromResult(new EntryInventoryPreparation(result, commits ? [RefillCommit] : []));
        }
    }

    /// <summary>
    /// The entry body with its batch standing in as one frame the departure cases read past; the batch's checks and
    /// every frame after the batch are the production body's.
    /// </summary>
    private sealed class FixedEntryBody : ISessionEntryBody
    {
        private readonly SelectedCharacterEntryBody production = ProtocolAlgorithmFixture.EntryBody();

        public ValueTask WriteAsync(SessionEntrySlot slot, SessionEntryState entry, ISessionEntryFrames frames,
            CancellationToken cancellationToken)
        {
            if (ReferenceEquals(slot, SessionEntrySlots.BatchOpening))
            {
                SelectedCharacterEntryBody.ValidatePrePublication(entry);
                return frames.RegisterAsync(new EntryState(), cancellationToken);
            }
            return slot == SessionEntrySlots.BatchBody || slot == SessionEntrySlots.BatchEvents
                || slot == SessionEntrySlots.BatchWallet || slot == SessionEntrySlots.BatchClosing
                ? ValueTask.CompletedTask
                : production.WriteAsync(slot, entry, frames, cancellationToken);
        }

        private sealed record EntryState : IGameNotiMessage
        {
            public ServerMessageType MessageType => ServerMessageType.GameStateSynchronization;
        }
    }

    /// <summary>Everyone already in the world reads as the selected character's own entry view.</summary>
    private sealed class FixedCurrentViews(SelectCharacterResult result) : ISelectedCharacterCurrentViewDomainService
    {
        public ValueTask<SelectCharacterResult?> TryLoadAsync(SelectedSessionIdentity session, CancellationToken cancellationToken) =>
            ValueTask.FromResult<SelectCharacterResult?>(result);
    }

    private sealed class NoExpiredItems(List<string> ledger) : IExpiredCharacterItemCleanupDomainService
    {
        public ValueTask<ExpiredItemCleanupResult> CleanupAsync(AccountId accountId, CharacterId characterId,
            CancellationToken cancellationToken)
        {
            ledger.Add("expired-items");
            return ValueTask.FromResult(new ExpiredItemCleanupResult(true, []));
        }
    }
}

/// <summary>A leaver and everything around it that its departure releases or announces to.</summary>
/// <param name="Peer">Stands in the leaver's town area, which is also where its store is.</param>
/// <param name="Visitor">Visits the leaver's store from another area.</param>
/// <param name="PartyMember">The other member of the leaver's party.</param>
/// <param name="RaidMate">Hears the leaver's raid recruitment change.</param>
/// <param name="ConversationPartner">The other member of the leaver's conversation.</param>
/// <param name="Friend">Keeps the leaver as a friend.</param>
/// <param name="RecentPartner">Keeps the leaver as a recent party partner.</param>
/// <param name="GuildMate">The other member of the leaver's guild.</param>
internal sealed record Surroundings(
    SelectedSessionIdentity Leaver,
    ExpertStoreSnapshot Store,
    SelectedSessionIdentity Peer,
    SelectedSessionIdentity Visitor,
    SelectedSessionIdentity PartyMember,
    SelectedSessionIdentity RaidMate,
    SelectedSessionIdentity ConversationPartner,
    ChatConversationId Conversation,
    SelectedSessionIdentity Friend,
    SelectedSessionIdentity RecentPartner,
    SelectedSessionIdentity GuildMate);

/// <summary>Trade, street assault, aura teleport and stall services a departure test world holds; absent by default.</summary>
internal sealed class SessionDepartureOccupancies
{
    public Dfo.Server.Abstractions.Trade.IPlayerTradeDomainService Trades { get; set; } =
        TestRequired.Absent<Dfo.Server.Abstractions.Trade.IPlayerTradeDomainService>();
    public IStreetAssaultInvitationDomainService StreetAssaultInvitations { get; set; } =
        TestRequired.Absent<IStreetAssaultInvitationDomainService>();
    public IStreetAssaultBattleDomainService StreetAssaultBattles { get; set; } = TestRequired.Absent<IStreetAssaultBattleDomainService>();
    public IAuraPartyTeleportDomainService AuraTeleports { get; set; } = TestRequired.Absent<IAuraPartyTeleportDomainService>();
    public Dfo.Server.Abstractions.PrivateStore.IPrivateStoreDomainService PrivateStores { get; set; } =
        TestRequired.Absent<Dfo.Server.Abstractions.PrivateStore.IPrivateStoreDomainService>();
    public Dfo.Server.Abstractions.PrivateStore.IPrivateStoreQueryDomainService PrivateStoreQuery { get; set; } =
        TestRequired.Absent<Dfo.Server.Abstractions.PrivateStore.IPrivateStoreQueryDomainService>();
}
