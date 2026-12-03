using Dfo.Server.Abstractions.UsageQuotas;

namespace Dfo.Server.Abstractions.World;

/// <summary>Who settles a party wipe in an ordinary-engine run.</summary>
public enum DungeonPartyWipePolicy : byte
{
    /// <summary>The run's wipe deadline ends it and returns the party to town.</summary>
    OrdinaryTimer,

    /// <summary>The altar records a failed challenge and plays its own transition.</summary>
    AltarFailure,

    /// <summary>The tournament eliminates the entrant and shows its completion screen.</summary>
    TournamentElimination,

    /// <summary>The guardian altar owns its result screen and its own return deadline.</summary>
    Guardian,
}

/// <summary>Whether a dead participant may be revived with a coin, and who else must agree.</summary>
public enum DungeonRevivalPolicy : byte
{
    Ordinary,
    Forbidden,
    TournamentLife,
    AltarLife,
    DarkElfRuinsLife,
    AntonRaidSquad,
}

/// <summary>
/// The answers a run kind gives to decisions several kinds share. Behaviour belonging to one kind
/// alone stays with that kind's plan; this table only holds what callers used to work out by
/// testing several plans at once.
/// </summary>
/// <param name="EndsOnBossClear">
/// Whether killing the boss room opens the ordinary clear and pays the boss-clear reward. The
/// tournament and the altar settle through their own rounds instead.
/// </param>
/// <param name="AppliesFailureWeakness">
/// Whether failing the run applies weakness, before the archive's give-up exemption is applied.
/// </param>
/// <param name="DrawsClearCards">Whether the clear draws card rewards.</param>
/// <param name="UnlocksDifficulty">Whether a clear raises the character's recorded difficulty.</param>
/// <param name="AllowsOrdinaryRechallenge">
/// Whether leaving after a clear may restore the ordinary maze for an immediate retry.
/// </param>
/// <param name="QuotaFamily">The usage quota refreshed when a room finishes loading.</param>
public sealed record DungeonRunCapabilities(
    bool EndsOnBossClear,
    bool AppliesFailureWeakness,
    bool DrawsClearCards,
    bool UnlocksDifficulty,
    bool AllowsOrdinaryRechallenge,
    DungeonRevivalPolicy Revival,
    DungeonPartyWipePolicy PartyWipe,
    UsageQuotaFamily? QuotaFamily)
{
    /// <summary>Opens the native reward panel with a free reveal that grants no card rewards.</summary>
    public bool PresentsEmptyClearCards { get; init; }
    public bool PresentsClearCards => DrawsClearCards || PresentsEmptyClearCards;

    private static readonly DungeonRunCapabilities OrdinaryRun = new(
        EndsOnBossClear: true, AppliesFailureWeakness: true, DrawsClearCards: true, UnlocksDifficulty: true,
        AllowsOrdinaryRechallenge: true, DungeonRevivalPolicy.Ordinary, DungeonPartyWipePolicy.OrdinaryTimer,
        QuotaFamily: null);

    public static DungeonRunCapabilities Of(DungeonRunKind kind) => kind switch
    {
        DungeonRunKind.Ordinary or DungeonRunKind.AncientGate or DungeonRunKind.Dimension or DungeonRunKind.GiantDragon
            or DungeonRunKind.SouthernDale or DungeonRunKind.TauKingdom or DungeonRunKind.SealedTreasure
            or DungeonRunKind.GoldSilverHorn or DungeonRunKind.Couple or DungeonRunKind.SeaChase => OrdinaryRun,
        DungeonRunKind.Beanstalk => OrdinaryRun with
        {
            DrawsClearCards = false, UnlocksDifficulty = false, AllowsOrdinaryRechallenge = false,
        },
        DungeonRunKind.LostLand => OrdinaryRun with
        {
            EndsOnBossClear = false, AppliesFailureWeakness = false, DrawsClearCards = false,
            UnlocksDifficulty = false, AllowsOrdinaryRechallenge = false, QuotaFamily = UsageQuotaFamily.LostLand,
        },
        DungeonRunKind.EpicRoad => OrdinaryRun with
        {
            DrawsClearCards = false, PresentsEmptyClearCards = true, UnlocksDifficulty = false,
            AllowsOrdinaryRechallenge = false,
            QuotaFamily = UsageQuotaFamily.EpicRoad,
        },
        DungeonRunKind.MoroLaboratory => OrdinaryRun with
        {
            EndsOnBossClear = false, AppliesFailureWeakness = false, DrawsClearCards = false, PresentsEmptyClearCards = true,
            UnlocksDifficulty = false, AllowsOrdinaryRechallenge = false, QuotaFamily = UsageQuotaFamily.MoroLaboratory,
        },
        DungeonRunKind.HalloweenTrain or DungeonRunKind.YundyRun or DungeonRunKind.AdventurerVacation => OrdinaryRun with
        {
            EndsOnBossClear = false, AppliesFailureWeakness = false, DrawsClearCards = false,
            UnlocksDifficulty = false, AllowsOrdinaryRechallenge = false, Revival = DungeonRevivalPolicy.Forbidden,
        },
        DungeonRunKind.Heras => OrdinaryRun with { QuotaFamily = UsageQuotaFamily.HerasDungeon },
        DungeonRunKind.ThreeKingdoms => OrdinaryRun with
        {
            AllowsOrdinaryRechallenge = false, UnlocksDifficulty = false, DrawsClearCards = false,
            PresentsEmptyClearCards = true,
            QuotaFamily = UsageQuotaFamily.ThreeKingdoms,
        },

        DungeonRunKind.TerraRace => OrdinaryRun with
        {
            AppliesFailureWeakness = false, DrawsClearCards = false, PresentsEmptyClearCards = true, UnlocksDifficulty = false,
            AllowsOrdinaryRechallenge = false, Revival = DungeonRevivalPolicy.Forbidden,
        },
        DungeonRunKind.Hell => OrdinaryRun with { AllowsOrdinaryRechallenge = false },
        DungeonRunKind.GothicParty => OrdinaryRun with
        {
            UnlocksDifficulty = false, AllowsOrdinaryRechallenge = false, QuotaFamily = UsageQuotaFamily.GothicParty,
        },
        DungeonRunKind.Kronos => OrdinaryRun with
        {
            DrawsClearCards = false, PresentsEmptyClearCards = true, UnlocksDifficulty = false,
            AllowsOrdinaryRechallenge = false,
        },
        DungeonRunKind.GuildDungeon or DungeonRunKind.RoundTable => OrdinaryRun with
        {
            UnlocksDifficulty = false, AllowsOrdinaryRechallenge = false,
        },
        DungeonRunKind.BattleshipGracia => OrdinaryRun with
        {
            UnlocksDifficulty = false, AllowsOrdinaryRechallenge = false,
            QuotaFamily = UsageQuotaFamily.BattleshipGracia,
        },
        DungeonRunKind.Sao => OrdinaryRun with { AllowsOrdinaryRechallenge = false },
        DungeonRunKind.TreasureCity => OrdinaryRun with
        {
            UnlocksDifficulty = false, AllowsOrdinaryRechallenge = false,
        },
        DungeonRunKind.Mirror => OrdinaryRun with
        {
            UnlocksDifficulty = false, AllowsOrdinaryRechallenge = false, QuotaFamily = UsageQuotaFamily.MirrorDungeon,
        },
        DungeonRunKind.Despair => OrdinaryRun with
        {
            DrawsClearCards = false, UnlocksDifficulty = false, AllowsOrdinaryRechallenge = false,
        },
        DungeonRunKind.DarkElfRuins => OrdinaryRun with
        {
            DrawsClearCards = false, UnlocksDifficulty = false, AllowsOrdinaryRechallenge = false,
            Revival = DungeonRevivalPolicy.DarkElfRuinsLife,
        },
        DungeonRunKind.AntonRaid => OrdinaryRun with
        {
            DrawsClearCards = false, UnlocksDifficulty = false, AllowsOrdinaryRechallenge = false,
            Revival = DungeonRevivalPolicy.AntonRaidSquad,
        },
        DungeonRunKind.Tournament => OrdinaryRun with
        {
            EndsOnBossClear = false, AllowsOrdinaryRechallenge = false, Revival = DungeonRevivalPolicy.TournamentLife,
            PartyWipe = DungeonPartyWipePolicy.TournamentElimination, QuotaFamily = UsageQuotaFamily.TournamentDungeon,
        },
        DungeonRunKind.Altar => OrdinaryRun with
        {
            EndsOnBossClear = false, AppliesFailureWeakness = false, AllowsOrdinaryRechallenge = false,
            Revival = DungeonRevivalPolicy.AltarLife, PartyWipe = DungeonPartyWipePolicy.AltarFailure,
            QuotaFamily = UsageQuotaFamily.AltarDungeon,
        },
        DungeonRunKind.Guardian => OrdinaryRun with
        {
            AllowsOrdinaryRechallenge = false, Revival = DungeonRevivalPolicy.Forbidden,
            PartyWipe = DungeonPartyWipePolicy.Guardian,
        },
    };
}
