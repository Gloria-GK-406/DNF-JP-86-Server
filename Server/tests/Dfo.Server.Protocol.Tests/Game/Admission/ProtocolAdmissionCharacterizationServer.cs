using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Hosting;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Raids;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Application.Users;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.Parties;
using Dfo.Server.Data.Raids;
using Dfo.Server.Data.World;
using Dfo.Server.Infrastructure;
using Dfo.Server.Networking;
using Dfo.Server.Networking.Runtime;
using Dfo.Server.Persistence;
using Dfo.Server.Persistence.Database;
using Dfo.Server.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Protocol.Tests.Game.Admission;

/// <summary>
/// The server as the host composes it (every module over SQLite), driven only through its protocol entry: a request is
/// encoded as its client body, decoded by the registered decoder and handed to the network dispatcher, so it reaches
/// the CMD handler exactly as a client frame does. Any number of characters stand on their own accounts and
/// connections in one area of the Anton raid town, the one town where the raid recruitment can be held.
/// </summary>
/// <remarks>
/// <para>
/// Every occupancy is taken through its owner's own public write and committed as the command it stands in for:
/// <see cref="IDungeonParticipationDomainService.TryClaim"/>, the run store's entry, <see cref="IPvpRoomDomainService.CreateAsync"/>,
/// <see cref="IAntonRaidDomainService.Create"/>/<see cref="IAntonRaidDomainService.Request"/>/<see cref="IAntonRaidDomainService.Respond"/>
/// and <see cref="IPartyService"/>. Only content and configuration are stood in for: the raid town's map, the raid
/// rules, the duel maps, and which listener is a free-duel channel. Two seams are wired by hand because the select flow
/// is not run: <see cref="BindInventory"/> binds the containers character entry binds, and
/// <see cref="GuildVolunteerContent"/> also answers the character entry state and inventory with the complete fixture
/// payloads, as AccountStrikerSkillInfoFlowTests does, for a volunteer's appearance. Nothing here reads the archive.
/// </para>
/// <para>
/// Handlers and services are all taken from the container, so the judgement points moving from the protocol commands
/// into application services later does not touch these tests; they read only what a client reads (the messages
/// registered for its connection) and the owners' public queries.
/// </para>
/// </remarks>
internal sealed class ProtocolAdmissionCharacterizationServer : IAsyncDisposable
{
    public const int GeneralPort = 10011;

    /// <summary>The listener the stand-in channel resolution answers as a free-duel channel; every other is general.</summary>
    public const int DuelPort = 10068;

    public const byte RaidTown = 19;
    public static readonly TownAreaKey Area = new(1, RaidTown, 0);
    public static readonly CharacterPositionState Position = new(RaidTown, 0, 100, 100, 0);

    private readonly string path = Path.Combine(Path.GetTempPath(), $"dfo-admission-{Guid.NewGuid():N}.db");
    private readonly ServiceProvider services;
    private int lastId = 10;

    public ProtocolAdmissionCharacterizationServer(Action<IServiceCollection>? configure = null)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Database:Path"] = path,
            ["Networking:Enabled"] = "false",
        }).Build();
        var registration = new ServiceCollection();
        registration.AddLogging();
        registration.AddSingleton<IGameServerReadiness, NoListener>();
        new ApplicationModule().ConfigureServices(registration, configuration);
        new InfrastructureModule().ConfigureServices(registration, configuration);
        new PersistenceModule().ConfigureServices(registration, configuration);
        new NetworkingModule().ConfigureServices(registration, configuration);
        new ProtocolModule().ConfigureServices(registration, configuration);
        registration.AddSingleton<ITownDefinitionSource, RaidTownMap>();
        registration.AddSingleton<IPvpMapDefinitionSource, DuelMaps>();
        registration.AddSingleton<IAntonRaidContentSource, RaidRules>();
        registration.RemoveAll<IChannelEntryDomainService>();
        registration.AddSingleton<IChannelEntryDomainService, DuelListener>();
        configure?.Invoke(registration);
        Output = RecordedOutbound.AddTo(registration);
        services = registration.BuildServiceProvider();
        _ = services.GetRequiredService<SqliteDatabase>();
    }

    public RecordedOutbound Output { get; }
    public IServiceProvider Services => services;
    public T Get<T>() where T : notnull => services.GetRequiredService<T>();
    private DomainTransactionScope Scope => (DomainTransactionScope)Get<IDomainTransactionAccessor>();

    /// <summary>A character on an account and a connection of its own, in the world and standing in <see cref="Area"/>.</summary>
    public SelectedSessionIdentity Join(int port = GeneralPort)
    {
        var id = ++lastId;
        Sql($"""
            INSERT INTO accounts(account_id,m_id) VALUES({id},'admission-{id}');
            INSERT INTO characters(character_id,account_id,name,job,level,slot_index) VALUES({id},{id},'admission{id}',12,20,0);
            INSERT INTO character_stats(character_id,carried_gold) VALUES({id},100000);
            INSERT INTO character_condition(character_id,pc_room_state) VALUES({id},0);
            INSERT INTO character_pvp_record(character_id) VALUES({id});
            INSERT INTO character_pvp_skill_state(character_id) VALUES({id});
            INSERT INTO character_settings(character_id) VALUES({id});
            """);
        var connection = new NetworkConnectionContext(new($"admission-{id}"), NetworkEndpointKind.Game, port);
        Output.Connections.Add(connection);
        return TestGameplay.Run(services, () =>
        {
            var registry = Get<OnlineStateRegistry>();
            var user = registry.RegisterConnection(connection).OnlineUserId;
            registry.Authenticate(user, new AccountId(id));
            var session = SelectedSessionIdentity.Create(new(id), new(id), connection.ConnectionId,
                registry.GetRequiredUser(user).Generation, port);
            registry.Select(session);
            registry.EnterWorld(session);
            Get<IOnlineCharacterRuntimeDomainService>().Begin(session, Area, Position, true, 100);
            return session;
        });
    }

    /// <summary>
    /// Binds the character's bag and both cargos as character entry binds them (the select flow is not run here), so
    /// the inventory commands find the containers the items live in.
    /// </summary>
    public void BindInventory(SelectedSessionIdentity session) => Run(() =>
    {
        var registry = Get<ICharacterContainerDomainService>();
        foreach (var type in new[] { InventoryContainerType.Main, InventoryContainerType.PersonalCargo, InventoryContainerType.AccountCargo })
        {
            registry.Register(session.CharacterId, new PersistentItemContainer(
                type == InventoryContainerType.AccountCargo
                    ? ContainerId.ForAccount(session.AccountId, type)
                    : ContainerId.ForCharacter(session.CharacterId, type),
                new ContainerShape(type, 0), Get<IItemDomainStore>(), Get<IDomainTransactionAccessor>(),
                Get<IItemPlacementRuleService>(), Get<IItemSlotRuleService>()));
        }
        return true;
    });

    public void Sql(string sql)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    public T Run<T>(Func<T> body) => TestGameplay.Run(services, body);

    /// <summary>Runs <paramref name="body"/> in a writable transaction and commits it, as the command it stands in for.</summary>
    public Task<T> Commit<T>(Func<Task<T>> body) => TestGameplay.RunAsync(services, async () =>
    {
        await using var transaction = Scope.Begin();
        var result = await body();
        await transaction.CommitAsync(default);
        return result;
    });

    // ---- the protocol entry ----------------------------------------------------------------------------------------

    /// <summary>
    /// Sends one client frame of <paramref name="type"/> (selector 1) from <paramref name="session"/>'s connection, as
    /// the client encodes it, and returns what that frame registered for every connection.
    /// </summary>
    public async Task<Sent> SendAsync(SelectedSessionIdentity session, ushort type, params byte[] body)
    {
        Output.Clear();
        var metadata = new GameMessageMetadata(1, type, 0, 1) { InboundOrdinal = 1, SequenceIsFresh = true };
        var decoder = Get<GameMessageDecoderRegistry>().Find(1, type);
        Assert.NotNull(decoder);
        var request = decoder.Decode(metadata.WithRawBody(body), body);
        Assert.NotNull(request);
        await Get<INetworkMessageDispatcher>()
            .DispatchAsync(new NetworkDispatchContext(Output.Connections.Add(session.ConnectionId)), request, default);
        var sent = new Sent(session, Output.Entries.Where(entry => !entry.IsClose)
            .SelectMany(entry => entry.Messages.Select(message => (entry.Connection.ConnectionId, message))).ToArray());
        Output.Clear();
        return sent;
    }

    /// <summary>What one frame registered: <see cref="Reply"/> for its sender, <see cref="To"/> for anyone.</summary>
    public sealed record Sent(SelectedSessionIdentity Sender, IReadOnlyList<(NetworkConnectionId Connection, IServerNetworkMessage Message)> Messages)
    {
        public IReadOnlyList<IServerNetworkMessage> Reply => To(Sender);

        public IReadOnlyList<IServerNetworkMessage> To(SelectedSessionIdentity session) =>
            [.. Messages.Where(item => item.Connection == session.ConnectionId).Select(item => item.Message)];

        /// <summary>The sender's one message of <typeparamref name="T"/>.</summary>
        public T Single<T>() where T : IServerNetworkMessage => Assert.Single(Reply.OfType<T>());
    }

    // ---- owners' public writes and queries -------------------------------------------------------------------------

    public static PartyCharacterSnapshot PartyCharacter(SelectedSessionIdentity session) =>
        new(session.AccountId, session.CharacterId, session.WireUserId, new PartyDirectoryScope(1, 0, 0));

    /// <summary>A party invitation from <paramref name="inviter"/> pending with the party owner, as one sent before any occupancy.</summary>
    public void PartyInvitation(SelectedSessionIdentity inviter, SelectedSessionIdentity invitee) => Run(() =>
    {
        Assert.True(Get<IPartyService>().RequestInvite(PartyCharacter(inviter), PartyCharacter(invitee), new(0, 0, 0, 0)).Succeeded);
        return true;
    });

    /// <summary>A real party, the first leading it and the others joining in order (slots 1, 2, ...).</summary>
    public void Party(SelectedSessionIdentity leader, params SelectedSessionIdentity[] members) => Run(() =>
    {
        var parties = Get<IPartyService>();
        foreach (var member in members)
        {
            Assert.True(parties.RequestInvite(PartyCharacter(leader), PartyCharacter(member), new(0, 0, 0, 0)).Succeeded);
            Assert.True(parties.AcceptInvite(PartyCharacter(member), PartyCharacter(leader)).Succeeded);
        }
        return true;
    });

    /// <summary>The members of the real party <paramref name="session"/> is in, leader first; empty for a virtual party.</summary>
    public IReadOnlyList<CharacterId> PartyMembers(SelectedSessionIdentity session) => Run(() =>
    {
        var party = Get<IPartyService>().FindParty(PartyCharacter(session));
        return party.IsVirtual ? [] : (IReadOnlyList<CharacterId>)[.. party.Members.OrderBy(member => member.Slot).Select(member => member.CharacterId)];
    });

    public CharacterId? PartyLeader(SelectedSessionIdentity session) => Run(() =>
    {
        var party = Get<IPartyService>().FindParty(PartyCharacter(session));
        return party.IsVirtual ? (CharacterId?)null : party.Members.Single(member => member.WireUserId == party.LeaderWireUserId).CharacterId;
    });

    public static AntonRaidMember RaidMember(SelectedSessionIdentity session) => new(session, new byte[] { 1 }, 0, 0, 0);

    /// <summary>A raid recruitment led by <paramref name="leader"/>, with <paramref name="members"/> approved into it.</summary>
    public void Recruit(SelectedSessionIdentity leader, params SelectedSessionIdentity[] members) => Run(() =>
    {
        var raids = Get<IAntonRaidDomainService>();
        Assert.True(raids.Create(RaidMember(leader), "raid"u8.ToArray()).Succeeded);
        foreach (var member in members)
        {
            Assert.NotNull(raids.Request(RaidMember(member), RaidMember(leader)));
            Assert.True(raids.Respond(leader, member, true).Succeeded);
        }
        Assert.All(members.Append(leader), member => Assert.True(raids.IsRecruitingMember(member)));
        return true;
    });

    /// <summary>A committed participation with no run and no tower seat behind it.</summary>
    public Task<DungeonParticipationOwner> Claim(SelectedSessionIdentity session,
        DungeonParticipationMode mode = DungeonParticipationMode.Ordinary) => Commit(() =>
    {
        var owner = new DungeonParticipationOwner(mode, Guid.NewGuid());
        Assert.True(Get<IDungeonParticipationDomainService>().TryClaim([session.CharacterId], owner));
        return Task.FromResult(owner);
    });

    public Task Release(SelectedSessionIdentity session, DungeonParticipationOwner owner) => Commit(() =>
    {
        Get<IDungeonParticipationDomainService>().Release(session.CharacterId, owner);
        return Task.FromResult(true);
    });

    public DungeonParticipationOwner? Participation(SelectedSessionIdentity session) =>
        Run(() => Get<IDungeonParticipationDomainService>().Find(session.CharacterId));

    /// <summary>
    /// A committed run of <paramref name="members"/> (the first leading) through the real run store, which claims the
    /// ordinary participation as entry does. Entering a run does not move anyone in the town areas: that is the town
    /// transit's later step, so the members still stand in town here, as the run guard behind the town check needs.
    /// </summary>
    public Task<DungeonRunState> BeginRun(params SelectedSessionIdentity[] members) => Commit(() =>
    {
        var cell = new MazeCell(0, 0);
        var layout = new DungeonLayout(10000, 0, 1, 1, cell, cell, 60000, 1,
            new Dictionary<MazeCell, DungeonCellDefinition> { [cell] = DungeonCellDefinition.Fixed(60000) });
        var run = services.DungeonRuns().BeginParty(
            [.. members.Select((member, slot) => new DungeonRunParticipant(member.AccountId, member.CharacterId, (byte)slot, slot == 0))],
            layout, DungeonDifficulty.Normal);
        return Task.FromResult(run);
    });

    public DungeonRunState? RunOf(SelectedSessionIdentity session) =>
        Run(() => Get<IDungeonRunQueryDomainService>().Find(session.CharacterId));

    /// <summary>
    /// A committed duel room seat: <paramref name="owner"/> (on <see cref="DuelPort"/>) creates a room and takes seat 0.
    /// The commit also takes the owner out of town, as the room command's does.
    /// </summary>
    public Task<PvpRoomSnapshot> Seat(SelectedSessionIdentity owner, PvpBattleMode mode = PvpBattleMode.Individual) => Commit(async () =>
    {
        var outcome = await Get<IPvpRoomDomainService>().CreateAsync(
            new PvpRoomCreation(owner, 0, [0x41, 0x42], null, 1, mode), default);
        return Assert.IsType<PvpRoomOutcome.Changed>(outcome).After!;
    });

    public PvpRoomSnapshot? SeatOf(SelectedSessionIdentity session) =>
        Run(() => Get<IPvpRoomQueryDomainService>().FindSeated(session.CharacterId));

    /// <summary>Takes the character out of town through the town transit, as dungeon selection does, with no occupancy behind it.</summary>
    public Task LeaveTown(SelectedSessionIdentity session) => Commit(() =>
    {
        Assert.Single(Get<ITownTransitDomainService>().LeaveTown([session], TownAreaDepartureReason.DungeonSelection));
        return Task.FromResult(true);
    });

    public TownAreaMember? Standing(SelectedSessionIdentity session) => Run(() => Get<ITownAreaDomainService>().Find(session.CharacterId));

    public bool IsRecruitingMember(SelectedSessionIdentity session) => Run(() => Get<IAntonRaidDomainService>().IsRecruitingMember(session));

    public async ValueTask DisposeAsync()
    {
        await services.DisposeAsync();
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path }.ToString());
        SqliteConnection.ClearPool(connection);
        File.Delete(path);
    }

    // ---- content and configuration stand-ins -----------------------------------------------------------------------

    /// <summary>
    /// The guild volunteer content of AccountStrikerSkillInfoFlowTests: content 4 is the volunteer board, a level-80
    /// volunteer rents for 25000 gold with 25 uses, and a job-4 grow-1 striker offers skill 44 (learnt at level 30).
    /// </summary>
    public static void GuildVolunteerContent(IServiceCollection services)
    {
        services.AddSingleton<IGuildEconomySource>(TestRequired.Absent<IGuildEconomySource>((_, _) => new GuildContentCatalog(
            new Dictionary<uint, GuildContentDefinition> { [4] = new(4, GuildContentKind.Volunteer, 0, 1000, 1) },
            null, null, null, Volunteers: new(100, 25,
                new Dictionary<int, GuildVolunteerPrice> { [80] = new(25_000, 0) },
                TimeSpan.FromSeconds(20), new HashSet<int> { 200 }, new HashSet<int> { 17073 }))));
        services.AddSingleton<IAccountStrikerDefinitionSource, StrikerContent>();
        services.AddSingleton<ISkillRuleDefinitionSource, StrikerSkillRules>();
        // A volunteer's appearance is built from its entry state and inventory; these are the complete fixture
        // payloads rather than archive-derived stats, as in AccountStrikerSkillInfoFlowTests.
        var support = SelectCharacter.SelectCharacterPayloadTestData.CreateComplete();
        services.AddSingleton(TestRequired.Absent<ICharacterEntryStateDomainService>((_, args) =>
            ValueTask.FromResult(support.CharacterEntry with { CharacterId = (CharacterId)args![1]! })));
        services.AddSingleton(TestRequired.Absent<ICharacterInventoryEntryDomainService>((_, args) =>
            ValueTask.FromResult(support.CharacterInventory with { CharacterId = (CharacterId)args![1]!, Containers = [] })));
    }

    private sealed class StrikerContent : IAccountStrikerDefinitionSource
    {
        public AccountStrikerDefinition Load() => new(1, 1,
            new Dictionary<(int, int, int), int> { [(4, 1, 44)] = 4 },
            new Dictionary<(int, int), IReadOnlyList<int>>());
    }

    private sealed class StrikerSkillRules : ISkillRuleDefinitionSource
    {
        public SkillRuleCatalog Get(byte job) => new(
            new Dictionary<int, SkillRuleDefinition>
            {
                [44] = new(44, "", "", false, [], [], [], [], 30, 1, [], false, 0, 0, 0, true, 0, 0),
            },
            [], [], new HashSet<CharacterCareer>());
    }

    private sealed class NoListener : IGameServerReadiness
    {
        public bool NetworkEnabled => false;
        public bool IsReady => false;
    }

    /// <summary>The raid town with one walkable area.</summary>
    private sealed class RaidTownMap : ITownDefinitionSource
    {
        private static readonly TownDefinition Town = new(RaidTown, "Raid town", [new(0, "raid.map", TownAreaKind.Normal, 0, 0)]);
        public ValueTask<IReadOnlyList<TownDefinition>> GetAllAsync(CancellationToken ct) =>
            ValueTask.FromResult<IReadOnlyList<TownDefinition>>([Town]);
        public ValueTask<TownDefinition?> GetAsync(int id, CancellationToken ct) =>
            ValueTask.FromResult<TownDefinition?>(id == RaidTown ? Town : null);
        public ValueTask<MapGeometry?> GetMapGeometryAsync(string path, CancellationToken ct) =>
            ValueTask.FromResult<MapGeometry?>(path == "raid.map" ? new([], [new(0, 0, 1000, 1000)]) : null);
    }

    /// <summary>The raid rules ShopFixtureContent declares: four squads of up to four, twenty members.</summary>
    private sealed class RaidRules : IAntonRaidContentSource
    {
        public AntonRaidRules Load() => new(4, 20, default, default, default, 0, 0, 0, 0, []);
    }

    private sealed class DuelMaps : IPvpMapDefinitionSource
    {
        public PvpMapCatalog Load() => new([0, 101, 102]);
    }

    /// <summary>The channel kinds by listener: <see cref="DuelPort"/> is a free-duel channel, every other general; all on channel 1.</summary>
    private sealed class DuelListener : IChannelEntryDomainService
    {
        public ValueTask<ChannelEntryIdentity> ResolveAsync(int listenerPort, CancellationToken cancellationToken) =>
            ValueTask.FromResult(listenerPort == DuelPort
                ? new ChannelEntryIdentity(1, listenerPort, ChannelEntryKind.FreeDuel)
                : new ChannelEntryIdentity(1, listenerPort, ChannelEntryKind.General));

        public ValueTask<ChannelAdmissionRefusal?> RefuseAsync(ChannelEntryIdentity channel, AccountId accountId,
            CharacterId characterId, int characterLevel, CancellationToken cancellationToken) =>
            ValueTask.FromResult<ChannelAdmissionRefusal?>(null);

        public ValueTask<ChannelLoginEntry> ResolveLoginAsync(int listenerPort, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
