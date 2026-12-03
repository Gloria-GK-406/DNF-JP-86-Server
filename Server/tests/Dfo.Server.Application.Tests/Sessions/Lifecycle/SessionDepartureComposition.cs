using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Chat;
using Dfo.Server.Abstractions.Creatures;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.PrivateStore;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Raids;
using Dfo.Server.Abstractions.Relations;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Abstractions.Trade;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Data.World;
using Dfo.Server.Application.Activities;
using Dfo.Server.Application.Characters;
using Dfo.Server.Application.Chat;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Creatures;
using Dfo.Server.Application.Events;
using Dfo.Server.Application.Guilds;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.Marriage;
using Dfo.Server.Application.Parties;
using Dfo.Server.Application.PrivateStore;
using Dfo.Server.Application.Pvp;
using Dfo.Server.Application.Raids;
using Dfo.Server.Application.Relations;
using Dfo.Server.Application.Sessions;
using Dfo.Server.Application.Sessions.Lifecycle;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Application.Trade;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Application.World;
using Dfo.Server.Application.World.BossTower;
using Dfo.Server.Application.World.IllusionTower;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.AntonRaid;
using Dfo.Server.Protocol.Game.GuildPresence;
using Dfo.Server.Protocol.Game.OneToOneChat;
using Dfo.Server.Protocol.Game.Party;
using Dfo.Server.Protocol.Game.SessionDeparture;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Protocol.Game.UnitedFriend;
using Dfo.Server.Testing;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dfo.Server.Application.Tests.Sessions.Lifecycle;

/// <summary>The domain services a selected session's departure reaches, as a test world holds them.</summary>
/// <remarks>
/// What a world does not hold stands absent: an absent service answers every lookup with nothing, so its participant
/// samples nothing to do. The five required services are the ones the coordinator and the participants that always run
/// cannot do without.
/// </remarks>
internal sealed class SessionDepartureDomain
{
    public required DomainTransactionScope Scope { get; init; }
    public required ISelectedSessionDomainService Sessions { get; init; }
    public required IOnlineCharacterRuntimeDomainService Runtime { get; init; }
    public required ICharacterContainerDomainService Containers { get; init; }
    public required ITownAreaDomainService TownAreas { get; init; }
    public required IPartyService Parties { get; init; }

    /// <summary>The activity store whose entries the departure's fixed end removes; one over this world's scope and sessions unless supplied.</summary>
    public CharacterActivityStore Activities
    {
        get => activities ??= new(Scope, Sessions);
        init => activities = value;
    }

    private CharacterActivityStore? activities;
    public IExpertStoreDomainService Stores { get; init; } = TestRequired.Absent<IExpertStoreDomainService>();
    public IPvpLobbyDomainService Lobby { get; init; } = new PvpLobbyDomainService();
    public IReadOnlyList<ISelectedSessionPositionPersistence> Positions { get; init; } = [];
    public IChannelEntryDomainService Channels { get; init; } = new StubChannelEntryPolicy();
    public IDungeonRunDepartureDomainService Runs { get; init; } = TestRequired.Absent<IDungeonRunDepartureDomainService>();
    public IDungeonDepartureTrigger RunDepartures { get; init; } = new RecordingDungeonDepartures();
    public ICreatureRuntimeDomainService Creatures { get; init; } = TestRequired.Absent<ICreatureRuntimeDomainService>();
    public IIllusionTowerDomainService IllusionTower { get; init; } = TestRequired.Absent<IIllusionTowerDomainService>();
    public IReadOnlyList<IIllusionTowerDepartureSink> IllusionTowerSinks { get; init; } = [];
    public IBossTowerDomainService BossTower { get; init; } = TestRequired.Absent<IBossTowerDomainService>();
    public IReadOnlyList<IBossTowerDepartureSink> BossTowerSinks { get; init; } = [];
    public IMarriageHousingSessionDomainService Housing { get; init; } = TestRequired.Absent<IMarriageHousingSessionDomainService>();
    public IChatConversationDomainService Conversations { get; init; } = new ChatConversationDomainService();
    public ICharacterRelationQueryDomainService Relations { get; init; } = TestRequired.Absent<ICharacterRelationQueryDomainService>();
    public ICharacterIdentityQueryDomainService Identities { get; init; } = TestRequired.Absent<ICharacterIdentityQueryDomainService>();
    public IPvpRoomDomainService PvpRooms { get; init; } = TestRequired.Absent<IPvpRoomDomainService>();
    public IPvpSettlementDomainService PvpSettlement { get; init; } = TestRequired.Absent<IPvpSettlementDomainService>();
    public IReadOnlyList<IPvpRoomDepartureSink> PvpSinks { get; init; } = [];
    public IAntonRaidDomainService Raids { get; init; } = TestRequired.Absent<IAntonRaidDomainService>();
    public IGuildMembershipQueryDomainService Guilds { get; init; } = TestRequired.Absent<IGuildMembershipQueryDomainService>();
    public IPlayerTradeDomainService Trades { get; init; } = TestRequired.Absent<IPlayerTradeDomainService>();
    public IStreetAssaultInvitationDomainService StreetAssaultInvitations { get; init; } =
        TestRequired.Absent<IStreetAssaultInvitationDomainService>();
    public IStreetAssaultBattleDomainService StreetAssaultBattles { get; init; } = TestRequired.Absent<IStreetAssaultBattleDomainService>();
    public IAuraPartyTeleportDomainService AuraTeleports { get; init; } = TestRequired.Absent<IAuraPartyTeleportDomainService>();
    public IPrivateStoreDomainService PrivateStores { get; init; } = TestRequired.Absent<IPrivateStoreDomainService>();
    public IPrivateStoreQueryDomainService PrivateStoreQuery { get; init; } = TestRequired.Absent<IPrivateStoreQueryDomainService>();

    private CraneMinigameDomainService? crane;
    internal CraneMinigameDomainService Crane => crane ??= new(
        new(new(false, 0), TestRequired.Absent<ICraneMinigameDefinitionSource>(), TestRequired.Absent<IItemPlacementRuleService>()),
        Sessions, Runtime, TestRequired.Absent<ICharacterDomainService>(), TestRequired.Absent<IMaterialConsumptionDomainService>(),
        TestRequired.Absent<IItemDeliveryDomainService>(), Scope, TimeProvider.System);
    public IPcRoomTimePointDomainService PcRoomTimePoint { get; init; } = TestRequired.Absent<IPcRoomTimePointDomainService>();
}

/// <summary>Where the production participant set is assembled for tests; also the departure's projections.</summary>
/// <remarks>
/// Every production participant and projection is built here, the way their domains register them;
/// <see cref="SessionDepartureCompositionTests"/> holds both lists to the registrations, so a new one cannot be missed.
/// </remarks>
internal static class SessionDepartureComposition
{
    public static IReadOnlyList<ISessionDepartureParticipant> Participants(SessionDepartureDomain domain) =>
    [
        new SelectedSessionPositionDepartureParticipant(domain.Runtime, domain.Channels, domain.Positions),
        new CreatureDepartureParticipant(domain.Sessions, domain.Creatures),
        new AntonRaidLeaseDepartureParticipant(domain.Raids),
        new IllusionTowerDepartureParticipant(domain.IllusionTower, domain.IllusionTowerSinks),
        new BossTowerDepartureParticipant(domain.BossTower, domain.BossTowerSinks),
        new PartyDepartureParticipant(domain.Parties, domain.Sessions, domain.TownAreas),
        new DungeonRunDepartureParticipant(domain.Sessions, domain.Runs, domain.RunDepartures, domain.Raids),
        new ExpertStoreDepartureParticipant(domain.Stores, domain.TownAreas, domain.Sessions),
        new MarriageHousingDepartureParticipant(domain.Housing),
        new PvpLobbyDepartureParticipant(domain.Lobby),
        new PvpRoomDepartureParticipant(domain.PvpRooms, domain.PvpSettlement, domain.PvpSinks,
            NullLogger<PvpRoomDepartureParticipant>.Instance),
        new ConversationDepartureParticipant(domain.Conversations, domain.Sessions),
        new TownPeerDepartureParticipant(domain.TownAreas, domain.Sessions),
        new PublicUpgradeDepartureParticipant(TestRequired.DisabledPublicUpgrade, domain.TownAreas, domain.Sessions),
        new FriendDepartureParticipant(domain.Sessions, domain.Relations, domain.Identities,
            NullLogger<FriendDepartureParticipant>.Instance),
        new GuildDepartureParticipant(domain.Sessions, domain.Guilds, NullLogger<GuildDepartureParticipant>.Instance),
        new PlayerTradeDepartureParticipant(domain.Trades),
        new StreetAssaultInvitationDepartureParticipant(domain.StreetAssaultInvitations),
        new StreetAssaultBattleDepartureParticipant(domain.StreetAssaultBattles),
        new AuraPartyTeleportDepartureParticipant(domain.AuraTeleports, domain.TownAreas),
        new PrivateStoreDepartureParticipant(domain.PrivateStores, domain.PrivateStoreQuery),
        new CraneMinigameDepartureParticipant(domain.Crane),
        new PcRoomTimePointDeparture(domain.PcRoomTimePoint, TimeProvider.System),
    ];

    /// <summary>Every production projection, over what <paramref name="supplied"/> holds.</summary>
    public static IReadOnlyList<ISessionDepartureNoticeProjection> Projections(params object?[] supplied) =>
        SessionDepartureDeliveries.Projections(supplied);

    /// <summary>The one delivery over every production projection, in <paramref name="ordering"/>.</summary>
    public static SessionDepartureNoticeDelivery Delivery(IOutboundOrdering ordering, params object?[] supplied) =>
        SessionDepartureDeliveries.Delivery(ordering, supplied);

    public static SessionDepartureCoordinator Coordinator(SessionDepartureDomain domain, ISessionDepartureNoticeDelivery delivery) =>
        new(Participants(domain), domain.Scope, domain.Sessions, domain.Runtime, domain.Containers, domain.Activities, delivery,
            TestRequired.SessionSafety(domain.Sessions), NullLogger<SessionDepartureCoordinator>.Instance);

    public static ICommandSessionDeparture Command(SessionDepartureDomain domain, ISessionDepartureNoticeDelivery delivery) =>
        new CommandSessionDeparture(Coordinator(domain, delivery));

    /// <summary>Samples and departs <paramref name="session"/> on the running job, without the command gate.</summary>
    /// <remarks>
    /// For cases that read a departure's effects rather than its request: the footprint is an explicit test lease
    /// over exactly the owners sampling named, which is what the command gate would have held it to.
    /// </remarks>
    public static async ValueTask<SessionDepartureResult> DepartUngatedAsync(this SessionDepartureCoordinator coordinator,
        SelectedSessionIdentity session, bool notifyOwner)
    {
        var plan = await coordinator.CaptureAsync(session, notifyOwner);
        using var footprint = new TestEffectFootprints.Lease(
            [.. plan.Owners.Select(owner => new EffectFootprintOwner(owner.AccountId, owner.CharacterId, owner))]);
        return await coordinator.DepartAsync(plan, footprint, CancellationToken.None);
    }

    /// <summary>A delivery that only keeps what it was handed, for cases that read notices rather than frames.</summary>
    public static RecordingNoticeDelivery Recording() => new();

    /// <summary>The departure over a <see cref="SessionDepartureHarness"/> world, with its outbox and projections.</summary>
    public static ICommandSessionDeparture ComposeSessionDeparture(this SessionDepartureHarness world) =>
        Command(world.Domain(), world.ComposeDelivery());

    /// <summary>The delivery over the outbox, projections and party projection state of a <see cref="SessionDepartureHarness"/> world.</summary>
    public static SessionDepartureNoticeDelivery ComposeDelivery(this SessionDepartureHarness world) =>
        Delivery(world.Xo.Ordering, world.Xo.Game, world.Projections, world.ProjectionState, world.Parties, world.Sessions,
            world.Locations);

    /// <summary>The services of a <see cref="SessionDepartureHarness"/> world that its departure reaches.</summary>
    public static SessionDepartureDomain Domain(this SessionDepartureHarness world) => new()
    {
        Scope = world.Scope,
        Sessions = world.Sessions,
        Runtime = world.Runtime,
        Containers = world.Containers,
        TownAreas = world.Locations,
        Parties = world.Parties,
        Activities = world.Activities,
        Stores = world.Stores,
        Lobby = world.Lobby,
        Positions = [world.Positions],
        Channels = world.Channels,
        Runs = world.Runs,
        Creatures = world.Creatures,
        IllusionTower = world.IllusionTower,
        IllusionTowerSinks = [world.Sinks],
        BossTower = world.BossTower,
        BossTowerSinks = [world.Sinks],
        Conversations = world.Conversations,
        Relations = world.Relations,
        Identities = world.Relations,
        PvpRooms = world.PvpRooms,
        PvpSinks = [world.Sinks],
        Raids = world.Raids,
        Guilds = world.Guilds,
        Trades = world.Occupancies.Trades,
        StreetAssaultInvitations = world.Occupancies.StreetAssaultInvitations,
        StreetAssaultBattles = world.Occupancies.StreetAssaultBattles,
        AuraTeleports = world.Occupancies.AuraTeleports,
        PrivateStores = world.Occupancies.PrivateStores,
        PrivateStoreQuery = world.Occupancies.PrivateStoreQuery,
    };
}

/// <summary>Keeps every batch of notices it is handed, in order, and sends nothing.</summary>
internal sealed class RecordingNoticeDelivery : ISessionDepartureNoticeDelivery
{
    public List<IReadOnlyList<ISessionDepartureNotice>> Delivered { get; } = [];

    public ValueTask DeliverAsync(IReadOnlyList<ISessionDepartureNotice> notices, CancellationToken cancellationToken)
    {
        Delivered.Add(notices);
        return ValueTask.CompletedTask;
    }
}

/// <summary>Keeps every dungeon departure it is handed, in order, and finishes none of them.</summary>
/// <remarks>
/// Stands in for the protocol's departure finishes where a case reads only what the session departure hands over;
/// <paramref name="departed"/> lets a case place the hand-over among its other effects.
/// </remarks>
internal sealed class RecordingDungeonDepartures(Action<DungeonDeparture>? departed = null) : IDungeonDepartureTrigger
{
    public void BeforeWrite(DungeonDeparture departure) { }

    public List<DungeonDeparture> Departures { get; } = [];

    public ValueTask DepartAsync(DungeonDeparture departure, CancellationToken cancellationToken)
    {
        Departures.Add(departure);
        departed?.Invoke(departure);
        return ValueTask.CompletedTask;
    }
}
