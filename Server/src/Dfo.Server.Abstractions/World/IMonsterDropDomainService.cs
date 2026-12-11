using System.Collections.Immutable;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.World;

/// <summary>How a pre-rolled item is consumed when its Cell actor dies.</summary>
public enum RolledDropDelivery
{
    Ground,
    DirectQuestItem,
}

/// <summary>One pre-rolled kill outcome, before ground pieces have been numbered.</summary>
/// <param name="ItemId">
/// What it is. <b>Zero is gold</b>, and its <paramref name="Count"/> is the amount rather than a
/// number of pieces -- which is the client's own reading, confirmed against captured frames where
/// a kill paid 38, 44 and 131 under identifier zero.
/// </param>
/// <param name="Rarity">
/// What quality it was drawn at. Gold has none and reads as common. Carried rather than discarded
/// because a drop that a bonus produced has to be able to say so later, and because a log that
/// cannot name the quality cannot be used to check the rates.
/// </param>
/// <param name="Durability">
/// How much wear a piece of equipment is created with, from its own declaration. Zero for
/// everything that is not equipment. It is not on the wire -- the kill's frame has no field for
/// it -- but the piece has to reach the bag carrying it, because a piece banked at zero durability
/// is a broken one.
/// </param>
public readonly record struct RolledDrop(
    int ItemId,
    int Count,
    DropRarity Rarity,
    DropItemKind Kind,
    ushort Durability = 0,
    CharacterId? OwnerCharacterId = null,
    RolledDropDelivery Delivery = RolledDropDelivery.Ground,
    int QuestId = 0,
    int GrantLimit = 0)
{
    public bool RequiresOrdinaryDimensionEntry { get; init; }

    /// <summary>What the wire calls gold.</summary>
    public const int GoldItemId = 0;

    /// <summary>Whether this is gold rather than an item.</summary>
    public bool IsGold => this.ItemId == GoldItemId;
}

/// <summary>One thing a kill produced, under the number the client will name it by.</summary>
public readonly record struct MonsterDrop(ushort Number, RolledDrop Rolled)
{
    public int ItemId => this.Rolled.ItemId;

    public int Count => this.Rolled.Count;

    public bool IsGold => this.Rolled.IsGold;
}

/// <summary>Participant identity frozen at entry; no inventory or quest snapshot.</summary>
public readonly record struct MonsterDropParticipant(AccountId AccountId, CharacterId CharacterId);

/// <summary>
/// Values that identify this generation occasion. Mutable character facts are read inside the
/// domain service. Draw multipliers are an explicit immutable input shared by the generation batch. Participants are the run's members when the drop is generated, not the town party.
/// </summary>
public sealed record MonsterDropContext(
    DungeonRunId RunId,
    int DungeonId,
    int Seed,
    MazeCell Cell,
    int MapId,
    DungeonDifficulty Difficulty,
    ushort ActorSequence,
    int MonsterLevel,
    int MonsterRank,
    CharacterId CharacterId,
    ImmutableArray<MonsterDropParticipant> Participants,
    DropDrawMultipliers DrawMultipliers)
{
    /// <summary>Map monster's seventh integer; zero disables both random channels.</summary>
    public int RandomDropCount { get; init; } = 1;
    public int GiantDragonOrbBonusPercent { get; init; }
    public bool DeferIndependentDropsToDeath { get; init; }
    public bool AllowsActivityMonsterDrops { get; init; }
    public bool? EpicRoadEquipmentDrops { get; init; }
    public ImmutableArray<SharedEquipmentDropBenefit> SharedEquipmentBonuses { get; init; } = [];
    public IndependentDropSourceType SourceType { get; init; } = IndependentDropSourceType.Monster;
    public ImmutableHashSet<CharacterId>? DimensionOrdinaryEntrants { get; init; }
    public int PartyMemberCount => this.Participants.Length;
}

/// <summary>Where a contribution's drops join the ground list. The list order numbers the ground items on the wire.</summary>
public enum WorldDropPosition
{
    AfterMonsterDrops,
    AfterWorldTable,
}

/// <summary>
/// Drops an activity adds to a monster's ground loot while the run allows activity drops. Contributions only add:
/// each draws from its own seeded random and its drops join at its position, in registration order.
/// </summary>
public interface IWorldDropContribution
{
    WorldDropPosition Position => WorldDropPosition.AfterWorldTable;
    ValueTask<IReadOnlyList<RolledDrop>> DrawAsync(MonsterDropRequest request, CancellationToken ct);
}

/// <summary>Input shared by drop sources behind the generation boundary.</summary>
public sealed record MonsterDropRequest(int MonsterCode, MonsterDropContext Context)
{
    /// <summary>Which repetition this request draws; rules derive their random stream from it.</summary>
    public DropDrawRound Draw { get; init; }
    public CharacterId CharacterId => this.Context.CharacterId;
    public ushort ActorSequence => this.Context.ActorSequence;
    public int MonsterLevel => this.Context.MonsterLevel;
    public int MonsterRank => this.Context.MonsterRank;
    public int PartyMemberCount => this.Context.PartyMemberCount;
}

/// <summary>
/// Generates unnumbered monster drops. Ground generation runs once per monster; personal
/// generation runs once per recipient. Neither entry writes inventory or sends messages.
/// </summary>
public interface IMonsterDropDomainService
{
    ValueTask<IReadOnlyList<RolledDrop>> GenerateGroundAsync(
        int monsterId, MonsterDropContext context, CancellationToken cancellationToken);

    /// <summary>Generates only this participant's outcomes; ownership and delivery stay separate.</summary>
    ValueTask<IReadOnlyList<RolledDrop>> GeneratePersonalAsync(
        int monsterId, CharacterId characterId, MonsterDropContext context,
        CancellationToken cancellationToken);

    /// <summary>Only the independent table's ground outcomes, priced at the generating character's current level.</summary>
    ValueTask<IReadOnlyList<RolledDrop>> GenerateIndependentAsync(
        int monsterId, MonsterDropContext context, CancellationToken cancellationToken);

    /// <summary>One recipient's independent-table draw batch. The room applies the combined floor capacity.</summary>
    IReadOnlyList<RolledDrop> GeneratePersonalIndependent(int monsterId, MonsterDropContext context,
        byte playerLevel, byte recipientSlot, CancellationToken cancellationToken);
}
