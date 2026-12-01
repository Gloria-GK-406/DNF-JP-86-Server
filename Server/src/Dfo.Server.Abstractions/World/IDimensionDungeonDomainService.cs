using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.World;

public sealed record DimensionChroniclePool(IReadOnlyList<RolledDrop> Normal, IReadOnlyList<RolledDrop> Set);
public sealed record DimensionDungeonContent(IReadOnlySet<int> DungeonIds, int DailyEntries, int ExtraEntries,
    IReadOnlyDictionary<(int Job, int GrowType), DimensionChroniclePool> Pools, RolledDrop Fragment);
public interface IDimensionDungeonContentSource { DimensionDungeonContent Load(); }

public interface IDimensionDungeonRuleService
{
    int Initialize();
    bool IsDimension(int dungeonId);
    DimensionQuotaSnapshot Snapshot(DateOnly period, int used, int bonus = 0);
    bool HasMonsterReward(MonsterDropRequest request);
    DimensionChroniclePool MergePartyPools(IEnumerable<(int Job, int GrowType)> careers);
    IReadOnlyList<RolledDrop> DrawMonster(MonsterDropRequest request, ulong seed, DimensionChroniclePool? partyPool = null);
    ClearRewardCardFace? DrawCard(int dungeonId, ClearRewardCardFace ordinary, ulong seed);
}

public interface IDimensionDungeonDomainService
{
    ValueTask<DimensionQuotaSnapshot> ReadQuotaAsync(CharacterId character, CancellationToken ct);
    ValueTask<DimensionQuotaSnapshot> ReadQuotaAtAsync(CharacterId character, DateTimeOffset at, CancellationToken ct);
    ValueTask<bool> TryAddEntriesAsync(CharacterId character, int count, DateTimeOffset at, CancellationToken ct);
    ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct);
}
