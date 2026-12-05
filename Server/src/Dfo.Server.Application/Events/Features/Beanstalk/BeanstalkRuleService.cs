using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class BeanstalkRuleService(IDungeonDefinitionSource dungeons, BeanstalkRewardPolicy rewards)
{
    internal const int DungeonId = 4122;
    internal const int PotionId = 490001021;
    internal const int LeafId = 490001020;
    internal const int EggId = 490001023;
    internal const int MatureStage = 3;
    internal const int NpcId = 20145;
    internal const int NormalFoot = 110252;
    internal const int KronosFoot = 110253;
    private const int NormalMap = 25601;
    private const int KronosMap = 25602;

    internal bool Supports(int dungeonId) => dungeonId == DungeonId;
    internal static bool AllowsDifficulty(DungeonDifficulty difficulty) =>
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

    internal async ValueTask<int> LeafRewardAsync(DungeonRunState run, int level, CancellationToken ct) =>
        run is { ClearOpen: true, Layout: { IsPractice: false, Mode.Kind: DungeonRunKind.Ordinary } }
        && run.Layout.DungeonId != DungeonId
        && await dungeons.GetAsync(run.Layout.DungeonId, ct).ConfigureAwait(false) is { } dungeon
        && DungeonRecommendation.IsRecommended(dungeon, level) ? rewards.LeavesPerClear : 0;

    internal int EggReward(int monsterCode) => monsterCode switch
    {
        NormalFoot => rewards.NormalEggs,
        KronosFoot => rewards.KronosEggs,
        _ => 0,
    };
}

internal sealed record BeanstalkRewardPolicy(int LeavesPerClear, int NormalEggs, int KronosEggs);
