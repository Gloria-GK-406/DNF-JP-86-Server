using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed record MoroLaboratoryOptions(int DefenseSeconds, int RewardFragments);

internal sealed class MoroLaboratoryRuleService(ITownDefinitionSource towns, IDungeonStructureRuleService layouts,
    IItemCatalogSource items, MoroLaboratoryOptions options, IDailyResetRuleService daily)
{
    private const int DailyEntries = 3;
    private const int DefenseMapId = 25643;
    private const int TowerObjectId = 54948;
    private const int FragmentItemId = 490002385;
    private static readonly TownNpcPlacement Monie = new(2, 0, new(610, 285) { NpcId = 20180 }, FacesLeft: true);

    public static TownNpcPlacement? EntranceNpcAt(byte townId, byte areaId) =>
        townId == Monie.TownId && areaId == Monie.AreaId ? Monie : null;

    public DungeonAdmissionQuota AdmissionQuota(DateTimeOffset at) =>
        new(UsageQuotaFamily.MoroLaboratory, daily.PeriodDay(at), DailyEntries);

    public static byte RemainingEntries(DungeonAdmissionQuota quota, int used) =>
        checked((byte)Math.Max(0, quota.Maximum - used));

    public async ValueTask<bool> IsGateAsync(CharacterPositionState position, CancellationToken ct) =>
        (await towns.GetAsync(position.TownId, ct).ConfigureAwait(false))?.AreaAt(position.AreaId)
            is { Kind: TownAreaKind.DungeonGate, Operand1: MoroLaboratory.WorldMapId };

    public async ValueTask<EntrySpawnState> TestEntranceSpawnAsync(EntrySpawnState spawn, byte level, CancellationToken ct)
    {
        if (spawn.IsTransient || level < 30) return spawn;
        var gate = new CharacterPositionState(2, 68, 1110, 220, spawn.Direction);
        if (!await IsGateAsync(gate, ct).ConfigureAwait(false)) return spawn;
        return spawn with
        {
            TownId = gate.TownId, AreaId = gate.AreaId, X = gate.X, Y = gate.Y,
            SharesTownPresence = true, AnnounceAreaOnEntry = true,
        };
    }

    public async ValueTask<DungeonLayout?> PrepareAsync(DungeonEntryFacts facts, byte enemyLevel, CancellationToken ct)
    {
        var layout = await layouts.ResolveAsync(MoroLaboratory.DungeonId, facts, Random.Shared.Next(), ct).ConfigureAwait(false);
        if (layout is null || !layout.Cells.TryGetValue(layout.BossCell, out var boss)
            || !boss.BossMapCandidates.SequenceEqual([DefenseMapId])
            || await items.FindAsync(FragmentItemId, ct).ConfigureAwait(false) is not { Category: "material" })
            return null;
        return layout with
        {
            Mode = new DungeonRunMode.MoroLaboratory(DefenseMapId, TowerObjectId, options.DefenseSeconds,
                new(FragmentItemId, options.RewardFragments)),
            ConsumesFatigue = false,
            NoGiveupPenalty = true,
            FixedMonsterLevel = enemyLevel,
        };
    }
}
