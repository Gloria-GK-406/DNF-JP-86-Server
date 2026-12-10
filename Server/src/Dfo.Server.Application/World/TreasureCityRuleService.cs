using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.World;

internal sealed record TreasureCityOptions(bool Enabled, int DailyEntries, IReadOnlyList<int> TicketMilestones);

internal sealed class TreasureCityRuleService(ITreasureCityContentSource content, IDungeonStructureRuleService layouts,
    TreasureCityOptions options)
{
    internal const int DungeonId = 4107;
    internal const int TownId = 2;
    private const int WorldMapId = 14;

    private TreasureCityDefinition? definition;

    public bool Enabled => options.Enabled;
    public int DailyEntries => options.DailyEntries;
    public int LastMilestone => options.TicketMilestones.LastOrDefault();
    public bool GrantsTicketAt(int clears) => options.TicketMilestones.Contains(clears);

    public async ValueTask<TreasureCityDefinition?> DefinitionAsync(CancellationToken ct) =>
        definition ??= await content.ReadAsync(DungeonId, TownId, WorldMapId, ct).ConfigureAwait(false);

    public static bool CountsClearsOf(DungeonLayout layout) =>
        layout is { IsPractice: false, ConsumesFatigue: true, Mode.Kind: DungeonRunKind.Ordinary,
            Purpose.Kind: DungeonRunPurposeKind.Ordinary };

    public async ValueTask<bool> IsRecommendedAsync(int dungeonId, int level, CancellationToken ct) =>
        await layouts.GetDefinitionAsync(dungeonId, ct).ConfigureAwait(false) is { } dungeon
        && DungeonRecommendation.IsRecommended(dungeon, level);

    public static bool IsRoomShop(int shopId) => shopId is >= 1226 and <= 1230;

    public static bool IsRoomMerchant(int npcId) => npcId is >= 1103 and <= 1107;
}
