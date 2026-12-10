using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed record EpicRoadLootOptions(bool DropsEquipment);

internal sealed class EpicRoadRuleService(EpicRoadLootOptions loot)
{
    private const int MinimumLevel = 17;
    private const int EntryFatigue = 3;
    private const int BaseEntries = 10;
    private const int AbyssCoinItemId = 490003519;

    public DungeonAdmissionOptions AdmissionOptions { get; } = new() { RequireMinimumLevel = true };

    public static DungeonEntryFailure? AdmissionRefusal(DungeonEntryContext context)
    {
        if (context.IsRaidChannel || context.Participants.Count != 1 || context.RequestMode != 0
            || context.PracticeMode != 0 || context.MirrorQuestId is not null
            || context.Facts.Intent.Kind is not (DungeonEntryIntentKind.Interactive or DungeonEntryIntentKind.Directed))
            return DungeonEntryFailure.MissingPrerequisite;

        return context.Facts.Difficulty == DungeonDifficulty.Normal ? null : DungeonEntryFailure.DifficultyNotUnlocked;
    }

    public static bool IsEntrance(CharacterPositionState? position) =>
        position is { TownId: IEpicRoadDomainService.TownId, AreaId: IEpicRoadDomainService.GateArea };

    public static bool? ShopLocationAllows(int npcId, int shopId, TownAreaKey? area)
    {
        if (npcId != IEpicRoadDomainService.ShopNpcId && shopId != IEpicRoadDomainService.ShopId)
            return null;

        return npcId == IEpicRoadDomainService.ShopNpcId && shopId == IEpicRoadDomainService.ShopId
            && area is { TownId: IEpicRoadDomainService.TownId, AreaId: IEpicRoadDomainService.GateArea };
    }

    public static bool MeetsMinimumLevel(int level) => level >= MinimumLevel;

    public static bool HasEntryFatigue(int remaining) => remaining >= EntryFatigue;

    public DungeonLayout PrepareLayout(DungeonLayout layout, byte level) => layout with
    {
        Mode = new DungeonRunMode.EpicRoad(loot.DropsEquipment),
        FixedMonsterLevel = level,
        EntryOnlyFatigue = EntryFatigue,
    };

    public static byte RemainingEntries(int used, int bonus) =>
        checked((byte)Math.Clamp(BaseEntries + bonus - used, 0, byte.MaxValue));

    public static bool CanAddBonusEntry(int bonus) => bonus < byte.MaxValue - BaseEntries;

    // These are the three variants with the same coin and weighted equipment rows in independent_drop.etc.
    public static MonsterDropRequest? PrepareIndependentRewards(MonsterDropRequest request) =>
        request.MonsterCode is 140019 or 140020 or 140021
            ? request with { Context = request.Context with { DrawMultipliers = DropDrawMultipliers.Default } }
            : null;

    public static IReadOnlyList<RolledDrop> EligibleGroundRewards(IReadOnlyList<RolledDrop> drops, bool equipmentEnabled) =>
        equipmentEnabled ? drops : drops.Where(drop => drop.ItemId == AbyssCoinItemId).ToArray();

    // DGN6004 declares [no disjoint drop rarity] epic.
    public static bool ProhibitsDisjoint(DungeonRunMode mode, GroundPiece piece) =>
        mode is DungeonRunMode.EpicRoad && piece.Rarity == DropRarity.Epic && piece.FromKillActorSequence is not null;
}
