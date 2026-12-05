using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class BeanstalkRuleService(IDungeonDefinitionSource dungeons, BeanstalkRewardPolicy rewards)
{
    private const int DungeonId = 4122;
    private const int PotionId = 490001021;
    private const int LeafId = 490001020;
    private const int EggId = 490001023;
    private const int MatureStage = 3;
    private const int NpcId = 20145;
    private const int NormalFoot = 110252;
    private const int KronosFoot = 110253;
    private const int NormalMap = 25601;
    private const int KronosMap = 25602;

    internal bool Supports(int dungeonId) => dungeonId == DungeonId;
    internal bool OwnsShop(int npcId) => npcId == NpcId;
    internal BeanstalkCalendarFacts CalendarFacts() => new(PotionId, DungeonId);

    internal BeanstalkItemAction ItemAction(int itemId) => itemId switch
    {
        LeafId => BeanstalkItemAction.CraftPotion,
        PotionId => BeanstalkItemAction.Cultivate,
        _ => BeanstalkItemAction.Unsupported,
    };

    internal BeanstalkCultivation? Cultivation(int stage, BusinessSlot slot) =>
        stage < MatureStage ? new(stage + 1, new(slot, PotionId, 1)) : null;

    internal int? EntryResetStage(int stage) => stage == MatureStage ? 0 : null;

    internal bool AllowsEntryRequest(DungeonEntryContext entry) =>
        Supports(entry.DungeonId) && entry.Participants.Count == 1 && entry.RequestMode == 0
        && entry.PracticeMode == 0 && entry.MirrorQuestId is null
        // Town selection records its origin. Beanstalk verifies the room from the selected session.
        && (entry.Facts.Intent with { SelectionOrigin = null }) == DungeonEntryIntent.Directed(entry.DungeonId);

    internal bool AllowsDifficulty(DungeonDifficulty difficulty) =>
        difficulty is DungeonDifficulty.Normal or DungeonDifficulty.Tier3;

    internal DungeonLayout? Plan(DungeonLayout layout, byte level)
    {
        if (layout.StartCell != layout.BossCell || layout.Cells.Count != 1
            || !layout.Cells.TryGetValue(layout.BossCell, out var room)
            || !room.BossMapCandidates.Contains(NormalMap) || !room.BossMapCandidates.Contains(KronosMap))
            return null;
        // The stock maze lists the event's only room under boss candidates.
        var mapId = (uint)layout.Seed % 10 == 0 ? KronosMap : NormalMap;
        return layout with
        {
            Cells = new Dictionary<MazeCell, DungeonCellDefinition> { [layout.StartCell] = room with { MapCandidates = [mapId] } },
            Mode = new DungeonRunMode.Plain(DungeonRunKind.Beanstalk),
            ConsumesFatigue = false,
            FixedMonsterLevel = level,
            RequiredCombatantCodes = [NormalFoot, KronosFoot],
        };
    }

    internal async ValueTask<ItemDeliveryGrant?> LeafRewardAsync(DungeonRunState run, int level, CancellationToken ct) =>
        run is { ClearOpen: true, Layout: { IsPractice: false, Mode.Kind: DungeonRunKind.Ordinary } }
        && run.Layout.DungeonId != DungeonId
        && await dungeons.GetAsync(run.Layout.DungeonId, ct).ConfigureAwait(false) is { } dungeon
        && DungeonRecommendation.IsRecommended(dungeon, level) && rewards.LeavesPerClear > 0 ? new(LeafId, rewards.LeavesPerClear) : null;

    internal ItemDeliveryGrant? EggReward(int monsterCode) => monsterCode switch
    {
        NormalFoot when rewards.NormalEggs > 0 => new(EggId, rewards.NormalEggs),
        KronosFoot when rewards.KronosEggs > 0 => new(EggId, rewards.KronosEggs),
        _ => null,
    };
}

internal enum BeanstalkItemAction { Unsupported, CraftPotion, Cultivate }

internal sealed record BeanstalkCultivation(int NextStage, MaterialCost Cost);

internal sealed record BeanstalkRewardPolicy(int LeavesPerClear, int NormalEggs, int KronosEggs);
