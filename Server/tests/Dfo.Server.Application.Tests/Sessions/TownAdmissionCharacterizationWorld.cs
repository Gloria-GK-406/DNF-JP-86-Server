using System.Collections.Immutable;
using Dfo.Server.Abstractions.Accounts;
using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.ExpertJobs;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.PrivateStore;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Raids;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Trade;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Pvp;
using Dfo.Server.Application.Tests.Inventory;
using Dfo.Server.Application.Tests.World;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Application.Users;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.ExpertJobs;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.Parties;
using Dfo.Server.Data.Raids;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Tests.Sessions;

/// <summary>
/// The application as the host composes it (<see cref="ShopFixture"/>: SQLite, every module), with any number of
/// characters on their own accounts and connections standing in one area of the Anton raid town -- the one town where
/// every town-side point under test can be asked at the same place: the raid recruitment needs that town, the expert
/// store needs a walkable area, the others only need a town standing.
/// </summary>
/// <remarks>
/// <para>
/// Every occupancy is taken through its owner's own public write: <see cref="IPrivateStoreDomainService.OpenAsync"/>,
/// <see cref="IExpertStoreGameplayDomainService.OpenAsync"/> or <see cref="IExpertStoreDomainService.TryOpen"/>,
/// <see cref="IPlayerTradeDomainService.Invite"/>/<see cref="IPlayerTradeDomainService.Accept"/>, the street assault
/// owners, <see cref="IPvpRoomDomainService.CreateAsync"/>, <see cref="IAntonRaidDomainService.Create"/> and
/// <see cref="IPartyService"/>. Only what is content or configuration is stood in for: the raid town's map, the
/// expert machines' definitions, the duel listener's channel kind, the duel maps, and the street assault switches.
/// </para>
/// <para>Every service is taken from the container, so a later change of their constructors does not touch these tests.</para>
/// </remarks>
internal sealed class TownAdmissionCharacterizationWorld : IDisposable
{
    public const int GeneralPort = 10011;

    /// <summary>The listener the stand-in channel resolution answers as a free-duel channel; every other is general.</summary>
    public const int DuelPort = 10068;

    public const byte RaidTown = 19;
    public static readonly TownAreaKey Area = new(1, RaidTown, 0);
    public static readonly CharacterPositionState Position = new(RaidTown, 0, 100, 100, 0);
    public static readonly ExpertStorePlacement Placement = new(ExpertStoreKind.DisjointMachine, [0x41], 100, 100, 200, 0);

    private readonly ShopFixture shop;
    private int lastId = 10;

    public TownAdmissionCharacterizationWorld(Action<IServiceCollection>? configure = null) => shop = new ShopFixture(services =>
    {
        services.AddSingleton<ITownDefinitionSource, RaidTownMap>();
        services.AddSingleton<IExpertJobDefinitionSource, Machines>();
        services.AddSingleton<IPvpMapDefinitionSource, DuelMaps>();
        services.AddSingleton(new StreetAssaultProbes(Invitations: true, Battles: true));
        services.RemoveAll<IChannelEntryDomainService>();
        services.AddSingleton<IChannelEntryDomainService, DuelListener>();
        configure?.Invoke(services);
    });

    public IServiceProvider Services => shop.Services;
    public DomainTransactionScope Scope => (DomainTransactionScope)Services.GetRequiredService<IDomainTransactionAccessor>();
    public T Get<T>() where T : notnull => Services.GetRequiredService<T>();

    public void Dispose() => shop.Dispose();

    /// <summary>
    /// A character on an account and a connection of its own, in the world and standing in <see cref="Area"/>; its
    /// account holds the stall licence and the character an expert machine (grade 1, endurance 1, 100000 gold).
    /// </summary>
    public SelectedSessionIdentity Join(ExpertJobType job = ExpertJobType.Disjointer, int port = GeneralPort)
    {
        var id = ++lastId;
        shop.Sql($"""
            INSERT INTO accounts(account_id,m_id) VALUES({id},'town-{id}');
            INSERT INTO characters(character_id,account_id,name,job,level,slot_index) VALUES({id},{id},'town{id}',12,20,0);
            INSERT INTO character_stats(character_id,carried_gold) VALUES({id},100000);
            INSERT INTO character_condition(character_id,pc_room_state) VALUES({id},0);
            INSERT INTO character_pvp_record(character_id) VALUES({id});
            INSERT INTO character_pvp_skill_state(character_id) VALUES({id});
            INSERT INTO character_settings(character_id) VALUES({id});
            INSERT INTO character_expert_job(character_id,expert_job_type,disjoint_machine_endurance,disjoint_machine_grade,enchanter_endurance)
                VALUES({id},{(byte)job},{(job == ExpertJobType.Disjointer ? 1 : 0)},{(job == ExpertJobType.Disjointer ? 1 : 0)},{(job == ExpertJobType.Enchanter ? 1 : 0)});
            INSERT INTO account_premiums(account_id,premium_type,end_time) VALUES({id},{(int)PremiumServiceType.PrivateStoreLicense},5000000000);
            """);
        return Connect(id, port, $"town-admission-{id}");
    }

    internal SelectedSessionIdentity Reconnect(SelectedSessionIdentity old) =>
        Connect(old.CharacterId.Value, GeneralPort, $"town-admission-reconnected-{old.CharacterId.Value}");

    internal NetworkConnectionContext RemoveConnection(SelectedSessionIdentity session)
    {
        Assert.True(shop.Sender.Outbound.Connections.TryGet(session.ConnectionId, out var connection));
        shop.Sender.Outbound.Connections.AddOnFirstSight = false;
        shop.Sender.Outbound.Connections.Remove(session.ConnectionId);
        return Assert.IsType<NetworkConnectionContext>(connection);
    }

    internal ValueTask WireAsync(SelectedSessionIdentity from, ushort type, byte[] body)
    {
        Assert.True(shop.Sender.Outbound.Connections.TryGet(from.ConnectionId, out var connection));
        return DungeonExitLifecycleTests.WireOn(shop, Assert.IsType<NetworkConnectionContext>(connection), type, body);
    }

    private SelectedSessionIdentity Connect(int id, int port, string name)
    {
        var connection = new NetworkConnectionContext(new(name), NetworkEndpointKind.Game, port);
        shop.Sender.Outbound.Connections.Add(connection);
        return TestGameplay.Run(Services, () =>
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

    public Task<T> Run<T>(Func<Task<T>> body) => TestGameplay.RunAsync(Services, body);
    public T Run<T>(Func<T> body) => TestGameplay.Run(Services, body);

    /// <summary>Runs <paramref name="body"/> in a writable transaction and commits it, as the command it stands in for.</summary>
    public Task<T> Commit<T>(Func<Task<T>> body) => Run(async () =>
    {
        await using var transaction = Scope.Begin();
        var result = await body();
        await transaction.CommitAsync(default);
        return result;
    });

    /// <summary>Runs <paramref name="body"/> in a writable transaction left to roll back.</summary>
    public Task<T> RolledBack<T>(Func<Task<T>> body) => Run(async () =>
    {
        await using var transaction = Scope.Begin();
        return await body();
    });

    // ---- the points under test, as their commands ask them ---------------------------------------------------------

    /// <summary>P6: opens a stall where the character stands; <see cref="PrivateStoreRefusal.None"/> when it opened.</summary>
    public Task<PrivateStoreRefusal> OpenStall(SelectedSessionIdentity owner) => Commit(() => OpenStallHere(owner));

    /// <summary>P6 inside the caller's transaction.</summary>
    public async Task<PrivateStoreRefusal> OpenStallHere(SelectedSessionIdentity owner)
    {
        try
        {
            await Get<IPrivateStoreDomainService>().OpenAsync(owner, new(0, RaidTown, 0, 100, 100), null, default);
            return PrivateStoreRefusal.None;
        }
        catch (PrivateStoreRefusedException refused)
        {
            return refused.Refusal;
        }
    }

    /// <summary>P7: opens the character's disjoint machine store, outside any transaction as its command does.</summary>
    public Task<ExpertStoreRejection> OpenExpertStore(SelectedSessionIdentity owner) =>
        Run(async () => (await Get<IExpertStoreGameplayDomainService>().OpenAsync(owner, Placement, default)).Rejection);

    /// <summary>
    /// An expert store recorded for <paramref name="owner"/> through the owner's bare registration, which does not
    /// check the session: the only way to hold a store under a session other than the one asking.
    /// </summary>
    public ExpertStoreSnapshot HoldExpertStore(SelectedSessionIdentity owner) =>
        Run(() => Assert.IsType<ExpertStoreSnapshot>(Get<IExpertStoreDomainService>().TryOpen(owner, Area, Placement)));

    /// <summary>The same character under the next connection generation: a session that is not the current one.</summary>
    public static SelectedSessionIdentity AnotherSessionOf(SelectedSessionIdentity session) =>
        session with { ConnectionGeneration = session.ConnectionGeneration + 1 };

    /// <summary>P9: asks for a career change and rolls it back; an unadvanced character stops at <see cref="CareerChangeStatus.Unadvanced"/>.</summary>
    public Task<CareerChangeStatus> ChangeCareer(SelectedSessionIdentity session) => RolledBack(async () =>
        (await Get<ICareerChangeDomainService>().ChangeAsync(session, 1, null, DateTimeOffset.UtcNow, default)).Status);

    /// <summary>P10: a street assault invitation, committed when it is made.</summary>
    public Task<bool> InviteToAssault(SelectedSessionIdentity inviter, SelectedSessionIdentity invitee) =>
        Commit(async () => await Get<IStreetAssaultInvitationDomainService>().InviteAsync(inviter, invitee, default));

    /// <summary>P11: opens a street assault battle between the two in a transaction left to roll back; null when refused.</summary>
    public Task<StreetAssaultBattleEntry?> TryOpenBattle(SelectedSessionIdentity inviter, SelectedSessionIdentity invitee) =>
        RolledBack(() => Task.FromResult(Get<IStreetAssaultBattleDomainService>().Open(new(inviter, invitee))));

    /// <summary>A committed street assault battle; its commit takes both fighters out of town.</summary>
    public Task OpenBattle(SelectedSessionIdentity inviter, SelectedSessionIdentity invitee) => Commit(() =>
        Task.FromResult(Assert.IsType<StreetAssaultBattleEntry>(Get<IStreetAssaultBattleDomainService>().Open(new(inviter, invitee)))));

    /// <summary>Puts a character away from town back into <see cref="Area"/> through the town transit.</summary>
    public Task ReturnToTown(SelectedSessionIdentity session) => Run(async () =>
        Assert.Single(await Get<ITownTransitDomainService>().ReturnToTownAsync([new TownReturnRequest(session, Area.ChannelId, Position)], default)));

    public TownAreaMember? Standing(SelectedSessionIdentity session) => Run(() => Get<ITownAreaDomainService>().Find(session.CharacterId));

    /// <summary>P12: the read-only check the trade request command makes before it invites.</summary>
    public Task<bool> CanInviteToTrade(SelectedSessionIdentity actor, SelectedSessionIdentity target) => Run(async () =>
    {
        await using var transaction = Scope.Begin(readOnly: true);
        return await Get<IPlayerTradeDomainService>().CanInviteAsync(actor, target, default);
    });

    /// <summary>A trade between the two, accepted when <paramref name="accepted"/>.</summary>
    public IPlayerTradeSession Trade(SelectedSessionIdentity inviter, SelectedSessionIdentity invitee, bool accepted) => Run(() =>
    {
        var trades = Get<IPlayerTradeDomainService>();
        var trade = Assert.IsAssignableFrom<IPlayerTradeSession>(trades.Invite(inviter, invitee, 0));
        if (accepted) Assert.True(trades.Accept(trade));
        return trade;
    });

    /// <summary>A real party of the two, the first leading it.</summary>
    public void Party(SelectedSessionIdentity leader, SelectedSessionIdentity member) => Run(() =>
    {
        var parties = Get<IPartyService>();
        Assert.True(parties.RequestInvite(PartyCharacter(leader), PartyCharacter(member), new(0, 0, 0, 0)).Succeeded);
        Assert.True(parties.AcceptInvite(PartyCharacter(member), PartyCharacter(leader)).Succeeded);
        return true;
    });

    public bool InRealParty(SelectedSessionIdentity session) =>
        Run(() => Get<IPartyService>().KeyOf(session.CharacterId).Kind == PartyKeyKind.Real);

    public static PartyCharacterSnapshot PartyCharacter(SelectedSessionIdentity session) =>
        new(session.AccountId, session.CharacterId, session.WireUserId, new PartyDirectoryScope(1, 0, 0));

    public static AntonRaidMember RaidMember(SelectedSessionIdentity session) => new(session, new byte[] { 1 }, 0, 0, 0);

    /// <summary>A raid recruitment led by <paramref name="leader"/>, with <paramref name="members"/> approved into it.</summary>
    public uint Recruit(SelectedSessionIdentity leader, params SelectedSessionIdentity[] members) => Run(() =>
    {
        var raids = Get<IAntonRaidDomainService>();
        var raid = raids.Create(RaidMember(leader), "raid"u8.ToArray());
        Assert.True(raid.Succeeded);
        foreach (var member in members)
        {
            Assert.NotNull(raids.Request(RaidMember(member), RaidMember(leader)));
            Assert.True(raids.Respond(leader, member, true).Succeeded);
        }
        Assert.All(members.Append(leader), member => Assert.True(raids.IsRecruitingMember(member)));
        return raid.Number;
    });

    /// <summary>
    /// P13 as the room command makes it, inside the caller's transaction: <paramref name="owner"/> (on
    /// <see cref="DuelPort"/>) takes seat 0 of a new room. Committed, the seat also takes the owner out of town.
    /// </summary>
    public async Task<PvpRoomSnapshot> SeatHere(SelectedSessionIdentity owner)
    {
        var outcome = await Get<IPvpRoomDomainService>().CreateAsync(
            new PvpRoomCreation(owner, 0, [0x41, 0x42], null, 1, PvpBattleMode.Individual), default);
        var room = Assert.IsType<PvpRoomOutcome.Changed>(outcome).After!;
        Assert.NotNull(Get<IPvpRoomQueryDomainService>().FindSeated(owner.CharacterId));
        return room;
    }

    // ---- content and configuration stand-ins -----------------------------------------------------------------------

    /// <summary>The raid town with one walkable area and no NPC in it, as the expert store placement reads it.</summary>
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

    /// <summary>The disjoint machine and enchant shop definitions of ExpertStoreProtocolFlowTests.</summary>
    private sealed class Machines : IExpertJobDefinitionSource
    {
        private static readonly ExpertJobDefinition Disjointer = new(
            ExpertJobType.Disjointer, [20, 40], [1000], new HashSet<int>(), new HashSet<int>(),
            new Dictionary<int, byte>(), 0, 300, new Dictionary<int, int>(), new Dictionary<byte, int>())
        {
            MaximumStoreCharge = 1000,
            DisjointMachine = new(10, 1, 1, 2, 2, 0, 0, 0,
                new Dictionary<(int, int, int), DisjointMachineMaterialRule> { [(0, 1, 0)] = new(1000, 1, 0, 0, 0) },
                [], [], [new(1000, 100), new(2000, 200)],
                new Dictionary<int, int> { [2] = 500 }, new Dictionary<int, int> { [2] = 1 }),
        };

        private static readonly ExpertJobDefinition Enchanter = new(
            ExpertJobType.Enchanter, [20], [1000], new HashSet<int>(), new HashSet<int>(),
            new Dictionary<int, byte>(), 0, 300, new Dictionary<int, int>(), new Dictionary<byte, int> { [0] = 1 })
        {
            MaximumStoreCharge = 1000,
            Enchantment = new(new Dictionary<int, EnchanterCardRecipe>(),
                new Dictionary<int, EnchanterCardRate> { [1] = new([100], new(2, 2)) }, 1, 1, [new(1000, 100)]),
        };

        public ValueTask<ExpertJobDefinition?> FindAsync(ExpertJobType type, CancellationToken ct) =>
            ValueTask.FromResult(type switch
            {
                ExpertJobType.Disjointer => Disjointer,
                ExpertJobType.Enchanter => Enchanter,
                _ => (ExpertJobDefinition?)null,
            });

        public ValueTask<ExpertJobType?> FindDrawingJobAsync(int itemId, CancellationToken ct) => ValueTask.FromResult<ExpertJobType?>(null);
    }

    private sealed class DuelMaps : IPvpMapDefinitionSource
    {
        public PvpMapCatalog Load() => new([0, 101, 102]);
    }

    /// <summary>The channel kinds by listener, as PvpRoomFixture resolves them: <see cref="DuelPort"/> is a free-duel channel.</summary>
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
