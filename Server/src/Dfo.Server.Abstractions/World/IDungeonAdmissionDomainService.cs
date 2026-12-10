using System.Collections.Immutable;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.World;

public abstract record DungeonAdmissionCost;
public sealed record DungeonGoldAdmissionCost(int Amount) : DungeonAdmissionCost;
public sealed record DungeonMaterialAdmissionCost(int ItemId, int Count, bool AllowSharedMaterial) : DungeonAdmissionCost;
public sealed record DungeonQuotaAdmissionCost(UsageQuotaKey Key, UsageQuotaValue? Expected, int Used) : DungeonAdmissionCost;

public sealed record DungeonAdmissionOptions
{
    public bool Mirror { get; init; }
    public IReadOnlyDictionary<CharacterId, int> GoldCosts { get; init; } = new Dictionary<CharacterId, int>();
    public bool RequireMinimumLevel { get; init; }
    /// <summary>Check each member's ordinary map prerequisites and the leader's unlocked tiers, including maps with story entry.</summary>
    public bool EnforceOrdinaryOpening { get; init; }
    /// <summary>False only for domains that have already validated their own independent difficulty progression.</summary>
    public bool EnforceOrdinaryDifficulty { get; init; } = true;
    public bool? ConsumesFatigue { get; init; }
    public IReadOnlyList<int> RequiredQuestIds { get; init; } = [];
    public IReadOnlyList<HellTicketAlternative>? HellTickets { get; init; }
    public MirrorDungeonCatalog? MirrorCatalog { get; init; }
    public IReadOnlyList<DungeonRequiredItem>? RequiredItemsOverride { get; init; }
    public DungeonAdmissionQuota? Quota { get; init; }
    /// <summary>The exact energy-cut sortie that an authorized hatchery portal replaces.</summary>
    public DungeonRunId? RaidTransferFrom { get; init; }
}
/// <summary>The daily entry counter an admission charges. Only dungeon entry families have one.</summary>
public sealed record DungeonAdmissionQuota(UsageQuotaFamily Family, DateOnly Period, int Maximum, int? DungeonId = null)
{
    /// <summary>Effective per-character maximums supplied by the gameplay owner, when allowances differ.</summary>
    public ImmutableDictionary<CharacterId, int>? ParticipantMaximums { get; init; }

    /// <summary>Whether this family counts dungeon entries; the others are not admission quotas.</summary>
    public static bool CountsEntries(UsageQuotaFamily family) => family switch
    {
        UsageQuotaFamily.MirrorDungeon or UsageQuotaFamily.DimensionDungeon or UsageQuotaFamily.DespairTower
            or UsageQuotaFamily.AltarDungeon or UsageQuotaFamily.TournamentDungeon or UsageQuotaFamily.HerasDungeon
            or UsageQuotaFamily.GoldSilverHorn or UsageQuotaFamily.LostLand or UsageQuotaFamily.MoroLaboratory or UsageQuotaFamily.RoundTable
            or UsageQuotaFamily.BattleshipGracia or UsageQuotaFamily.ThreeKingdoms or UsageQuotaFamily.GothicParty or UsageQuotaFamily.TreasureCity => true,
        UsageQuotaFamily.Consumable or UsageQuotaFamily.Premium or UsageQuotaFamily.ReviveCoin
            or UsageQuotaFamily.GiantDragonCrystalExchange or UsageQuotaFamily.AncientGate or UsageQuotaFamily.DailyBossTower or UsageQuotaFamily.EpicRoad => false,
    };

    /// <summary>The stored counter an entry of this family charges.</summary>
    public UsageQuotaKey Key => Family switch
    {
        UsageQuotaFamily.MirrorDungeon => UsageQuotaKey.Mirror("entries", Period),
        UsageQuotaFamily.DimensionDungeon => UsageQuotaKey.Dimension(Period),
        UsageQuotaFamily.DespairTower => UsageQuotaKey.Despair("entries", Period),
        UsageQuotaFamily.AltarDungeon => UsageQuotaKey.Altar(DungeonId ?? throw new InvalidDataException("Altar quota requires dungeon id."), Period),
        UsageQuotaFamily.TournamentDungeon => UsageQuotaKey.Tournament(DungeonId ?? throw new InvalidDataException("Tournament quota requires dungeon id."), Period),
        UsageQuotaFamily.HerasDungeon => UsageQuotaKey.Heras("entries", Period),
        UsageQuotaFamily.GoldSilverHorn => UsageQuotaKey.GoldSilverHorn(Period),
        UsageQuotaFamily.MoroLaboratory => UsageQuotaKey.MoroLaboratory(Period),
        UsageQuotaFamily.GothicParty => UsageQuotaKey.GothicParty(Period),
        UsageQuotaFamily.LostLand => UsageQuotaKey.LostLand(Period),
        UsageQuotaFamily.RoundTable => UsageQuotaKey.RoundTable(DungeonId ?? throw new InvalidDataException("Round Table quota requires dungeon id."), Period),
        UsageQuotaFamily.BattleshipGracia => UsageQuotaKey.BattleshipGraciaEntry(DungeonId ?? throw new InvalidDataException("Battleship quota requires dungeon id."), Period),
        UsageQuotaFamily.ThreeKingdoms => UsageQuotaKey.ThreeKingdoms(DungeonId
            ?? throw new InvalidDataException("Three Kingdoms quota requires dungeon id."), Period),
        UsageQuotaFamily.TreasureCity => UsageQuotaKey.TreasureCity("entries", Period),
        UsageQuotaFamily.Consumable or UsageQuotaFamily.Premium or UsageQuotaFamily.ReviveCoin
            or UsageQuotaFamily.GiantDragonCrystalExchange or UsageQuotaFamily.AncientGate or UsageQuotaFamily.DailyBossTower or UsageQuotaFamily.EpicRoad
            => throw new InvalidOperationException($"{Family} is not an entry quota."),
    };

    /// <summary>
    /// Whether <paramref name="used"/> entries exhaust this character's allowance. Zero means no entries
    /// for Dimension and no limit for the other families.
    /// </summary>
    public bool IsExhaustedBy(CharacterId character, int used)
    {
        var maximum = ParticipantMaximums is null ? Maximum : ParticipantMaximums[character];
        return Family == UsageQuotaFamily.DimensionDungeon ? used >= maximum : maximum > 0 && used >= maximum;
    }
}

/// <summary>Issued by the admission service for one participant in one entry transaction.</summary>
public interface IDungeonAdmissionPermit
{
    DungeonRunParticipant Participant { get; }
    ImmutableArray<DungeonAdmissionCost> Costs { get; }
}
public interface IDungeonAdmissionBatch
{
    ImmutableArray<IDungeonAdmissionPermit> Permits { get; }
}
public interface IDungeonAdmissionReceipt
{
    ImmutableArray<IDungeonAdmissionPermit> Permits { get; }
    IReadOnlyList<DungeonEntryInventoryChange> InventoryChanges { get; }
}
public sealed record DungeonAdmissionDecision(IDungeonAdmissionBatch? Batch, DungeonEntryAttempt? Refusal = null);
public sealed record DungeonAdmissionConsumption(IDungeonAdmissionReceipt? Receipt, DungeonEntryAttempt? Refusal = null);

public interface IDungeonAdmissionDomainService
{
    ValueTask<DungeonAdmissionDecision> PrepareAsync(DungeonEntryContext context, DungeonAdmissionOptions options, CancellationToken ct);
    ValueTask<DungeonAdmissionConsumption> ConsumeAsync(IDungeonAdmissionBatch batch, CancellationToken ct);
    DungeonEntryAttempt? BeginEntry(IDungeonAdmissionReceipt receipt, IReadOnlyList<DungeonRunParticipant> participants, int dungeonId);
    ValueTask<DungeonEntryAttempt> ExecuteAsync(DungeonEntryContext context, DungeonAdmissionOptions options,
        Func<IDungeonAdmissionReceipt, CancellationToken, ValueTask<DungeonEntryAttempt>> enter, CancellationToken ct);
}
