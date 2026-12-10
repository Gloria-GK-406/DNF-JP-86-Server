using System.Collections.Immutable;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Raids;
using Dfo.Server.Data.Guilds;

namespace Dfo.Server.Abstractions.World;

/// <summary>The gameplay an ordinary-engine run was admitted into.</summary>
/// <remarks>
/// Only the ordinary dungeon engine has kinds. The two towers keep their own runs and are told
/// apart by <see cref="DungeonParticipationMode"/>; folding them in here would force every
/// switch below to carry a "not this engine" arm.
/// <para>
/// Every decision that differs by kind switches over this enum and names each member, with no
/// discard arm. The build keeps CS8509 and drops only CS8524 (unnamed values), so a new kind
/// fails to compile at every decision that has not answered for it.
/// </para>
/// </remarks>
public enum DungeonRunKind : byte
{
    Ordinary,
    Dimension,
    Hell,
    Mirror,
    Sao,
    Despair,
    Tournament,
    Altar,
    Guardian,
    GiantDragon,
    SouthernDale,
    TauKingdom,
    SealedTreasure,
    Heras,
    GoldSilverHorn,
    Couple,
    LostLand,
    DarkElfRuins,
    AntonRaid,
    GuildDungeon,
    AncientGate,
    MoroLaboratory,
    RoundTable,
    Beanstalk,
    HalloweenTrain,
    BattleshipGracia,
    ThreeKingdoms,
    GothicParty,
    Kronos,

    YundyRun,
    TerraRace,
    AdventurerVacation,
    EpicRoad,
    TreasureCity,
    SeaChase,
}

/// <summary>
/// One run's kind and the plan its kind froze at entry. Exactly one of these exists per run,
/// which is what the former set of mutually exclusive nullable plans on the layout could not say.
/// </summary>
/// <remarks>
/// Closed: the constructor is private, so the nested records are the whole set. Kinds that carry
/// no entry-time plan share <see cref="Plain"/>.
/// </remarks>
public abstract record DungeonRunMode
{
    private DungeonRunMode() { }

    public abstract DungeonRunKind Kind { get; }

    public DungeonRunCapabilities Capabilities => this is BattleshipGracia { ForbidsRevival: true }
        ? DungeonRunCapabilities.Of(Kind) with { Revival = DungeonRevivalPolicy.Forbidden }
        : DungeonRunCapabilities.Of(Kind);

    public bool UsedOrdinaryDimensionEntry(CharacterId character) =>
        this is Dimension dimension && dimension.OrdinaryEntrants.Contains(character);

    public static Plain Ordinary { get; } = new(DungeonRunKind.Ordinary);

    /// <summary>A kind whose behaviour is fixed by its kind alone.</summary>
    public sealed record Plain : DungeonRunMode
    {
        public Plain(DungeonRunKind kind)
        {
            Kind = kind switch
            {
                DungeonRunKind.Ordinary or DungeonRunKind.SouthernDale
                    or DungeonRunKind.TauKingdom or DungeonRunKind.SealedTreasure or DungeonRunKind.Heras
                    or DungeonRunKind.GoldSilverHorn or DungeonRunKind.Couple or DungeonRunKind.Beanstalk
                    or DungeonRunKind.HalloweenTrain or DungeonRunKind.ThreeKingdoms => kind,
                DungeonRunKind.Dimension or DungeonRunKind.Hell or DungeonRunKind.Mirror or DungeonRunKind.Sao or DungeonRunKind.Despair
                    or DungeonRunKind.Tournament or DungeonRunKind.Altar or DungeonRunKind.Guardian
                    or DungeonRunKind.GiantDragon or DungeonRunKind.LostLand or DungeonRunKind.DarkElfRuins
                    or DungeonRunKind.AntonRaid or DungeonRunKind.GuildDungeon or DungeonRunKind.AncientGate
                    or DungeonRunKind.MoroLaboratory or DungeonRunKind.RoundTable or DungeonRunKind.BattleshipGracia or DungeonRunKind.GothicParty or DungeonRunKind.Kronos or DungeonRunKind.YundyRun or DungeonRunKind.TerraRace or DungeonRunKind.AdventurerVacation or DungeonRunKind.EpicRoad
                    or DungeonRunKind.TreasureCity or DungeonRunKind.SeaChase => throw new ArgumentException(
                        $"{kind} runs carry an entry plan.", nameof(kind)),
            };
        }

        public override DungeonRunKind Kind { get; }
    }

    public sealed record GothicParty(ItemDeliveryGrant Reward) : DungeonRunMode
    {
        public override DungeonRunKind Kind => DungeonRunKind.GothicParty;
    }

    public sealed record Dimension(ImmutableHashSet<CharacterId> OrdinaryEntrants) : DungeonRunMode
    {
        public override DungeonRunKind Kind => DungeonRunKind.Dimension;
    }

    public sealed record EpicRoad(bool DropsEquipment) : DungeonRunMode
    {
        public override DungeonRunKind Kind => DungeonRunKind.EpicRoad;
    }

    public sealed record MoroLaboratory(int DefenseMapId, int TowerObjectId, int DefenseSeconds,
        ItemDeliveryGrant Reward) : DungeonRunMode
    {
        public override DungeonRunKind Kind => DungeonRunKind.MoroLaboratory;

        public bool IsDefenseTower(int mapId, int objectCode) =>
            mapId == DefenseMapId && objectCode == TowerObjectId;
    }

    public sealed record RoundTable(DateOnly EntryDay) : DungeonRunMode
    {
        public override DungeonRunKind Kind => DungeonRunKind.RoundTable;
    }

    public sealed record LostLand(LostLandEntryPlan Plan) : DungeonRunMode
    {
        public override DungeonRunKind Kind => DungeonRunKind.LostLand;
    }

    public sealed record HerasTrial(HerasTrialPlan Plan) : DungeonRunMode
    {
        public override DungeonRunKind Kind => DungeonRunKind.Heras;
    }

    public sealed record AncientGate(AncientGateEntryPlan Plan) : DungeonRunMode
    {
        public override DungeonRunKind Kind => DungeonRunKind.AncientGate;
    }

    public sealed record Kronos(ItemDeliveryGrant Reward) : DungeonRunMode
    {
        public override DungeonRunKind Kind => DungeonRunKind.Kronos;
    }

    public sealed record YundyRun(YundyRunRules Rules) : DungeonRunMode
    {
        public override DungeonRunKind Kind => DungeonRunKind.YundyRun;
    }

    public sealed record TerraRace(TerraRacePlan Plan) : DungeonRunMode
    {
        public override DungeonRunKind Kind => DungeonRunKind.TerraRace;
    }

    public sealed record AdventurerVacation(string SeasonId) : DungeonRunMode
    {
        public override DungeonRunKind Kind => DungeonRunKind.AdventurerVacation;
    }

    public sealed record TreasureCity(Inventory.ItemDeliveryGrant ClearReward,
        ImmutableDictionary<int, TreasureCityMerchant> Merchants) : DungeonRunMode
    {
        public override DungeonRunKind Kind => DungeonRunKind.TreasureCity;
    }

    public sealed record SeaChase(Dfo.Server.Abstractions.Content.SeaChasePlan Plan) : DungeonRunMode
    {
        public override DungeonRunKind Kind => DungeonRunKind.SeaChase;
    }

    public sealed record Hell(HellEntryPlan Plan) : DungeonRunMode
    {
        public override DungeonRunKind Kind => DungeonRunKind.Hell;
    }

    public sealed record Mirror(MirrorDungeonRunIdentity Plan) : DungeonRunMode
    {
        public override DungeonRunKind Kind => DungeonRunKind.Mirror;
    }

    public sealed record Sao(SaoTowerEntryPlan Plan) : DungeonRunMode
    {
        public override DungeonRunKind Kind => DungeonRunKind.Sao;
    }

    public sealed record Despair(DespairTowerEntryPlan Plan) : DungeonRunMode
    {
        public override DungeonRunKind Kind => DungeonRunKind.Despair;
    }

    public sealed record Tournament(TournamentPlan Plan) : DungeonRunMode
    {
        public override DungeonRunKind Kind => DungeonRunKind.Tournament;
    }

    public sealed record Altar(AltarEntryPlan Plan) : DungeonRunMode
    {
        public override DungeonRunKind Kind => DungeonRunKind.Altar;
    }

    public sealed record Guardian(GuardianAltarAdmission Plan) : DungeonRunMode
    {
        public override DungeonRunKind Kind => DungeonRunKind.Guardian;
    }

    /// <summary>A giant dragon run; the time reward is absent when the archive declares none.</summary>
    public sealed record GiantDragon(GiantDragonTimeRewardPlan? TimeReward) : DungeonRunMode
    {
        public IReadOnlyList<GiantDragonCard> ClearCards { get; init; } = [];
        public override DungeonRunKind Kind => DungeonRunKind.GiantDragon;
    }

    public sealed record DarkElfRuins(DarkElfRuinsEntryPlan Plan) : DungeonRunMode
    {
        public override DungeonRunKind Kind => DungeonRunKind.DarkElfRuins;
    }

    public sealed record BattleshipGracia(DateOnly EntryDay, bool ForbidsRevival) : DungeonRunMode
    {
        public override DungeonRunKind Kind => DungeonRunKind.BattleshipGracia;
    }

    public sealed record AntonRaid(AntonRaidEntryIdentity Identity) : DungeonRunMode
    {
        public override DungeonRunKind Kind => DungeonRunKind.AntonRaid;
    }

    public sealed record GuildDungeon(GuildDungeonAdmission Admission) : DungeonRunMode
    {
        public override DungeonRunKind Kind => DungeonRunKind.GuildDungeon;
        public IReadOnlyDictionary<CharacterId, int> EntryLevels { get; init; } = new Dictionary<CharacterId, int>();
        public IReadOnlyDictionary<CharacterId, long> EntryMemberships { get; init; } = new Dictionary<CharacterId, long>();
        public bool Includes(GuildMembership member) => Admission.Guild == member.Guild.Id
            && EntryMemberships.TryGetValue(member.Member.Character, out var membershipId)
            && membershipId > 0 && membershipId == member.Member.MembershipId;
        public int? PartyBuffId { get; init; }
    }
}

public sealed record HalloweenTrainResult(uint Sections, uint CandyCarts);

/// <summary>
/// Runtime state that belongs to one kind of play and changes during the run. The plan frozen at entry stays on
/// <see cref="DungeonRunMode"/>; what the run changes lives here. The generic run carries this one slot, so a kind
/// with its own runtime state adds a nested record rather than another nullable field on the run.
/// </summary>
public abstract record DungeonRunModeState
{
    private DungeonRunModeState() { }

    /// <summary>The fever gauge, and the exploration limit once every participant has loaded.</summary>
    public sealed record LostLand(LostLandFeverState Fever, LostLandExplorationState? Exploration = null) : DungeonRunModeState;

    public sealed record HalloweenTrain(DateTimeOffset LoadedAt, HalloweenTrainResult? Result = null) : DungeonRunModeState;

    public sealed record GiantDragon(int ClearCardId) : DungeonRunModeState;
    public sealed record SeaChase(bool Succeeded) : DungeonRunModeState;

    public sealed record MoroLaboratory(DateTimeOffset EndsAt, DateTimeOffset? TowerDestroyedAt = null, bool? Won = null) : DungeonRunModeState;

    public sealed record HerasTrial(
        ImmutableHashSet<Dfo.Server.Abstractions.Content.MazeCell> UsedGates,
        HerasTrapResult? Pending = null,
        int ExperienceBonusPercent = 0,
        DateTimeOffset? BuffExpiresAt = null) : DungeonRunModeState
    {
        public int ExperienceBonusAt(DateTimeOffset at) =>
            BuffExpiresAt is { } expires && at < expires ? ExperienceBonusPercent : 0;
    }

    public sealed record YundyRun(DateTimeOffset StartedAt, int ReportedPickups = 0) : DungeonRunModeState
    {
        public bool Settled { get; init; }
        public ImmutableArray<BusinessSlot> RewardSlots { get; init; } = [];
    }

    public sealed record AdventurerVacation(int Score = 0, long LastReportAt = 0, bool Settled = false) : DungeonRunModeState;

    /// <summary>The epic piece shop outcome once the Hell room has settled.</summary>
    public sealed record Hell(bool EpicPieceShopSpawned) : DungeonRunModeState;

    public sealed record TreasureCity(ImmutableHashSet<int> PurchasedItems) : DungeonRunModeState;
}
