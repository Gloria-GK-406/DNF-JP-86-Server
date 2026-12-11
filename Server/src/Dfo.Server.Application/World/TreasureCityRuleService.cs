using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.World;

internal sealed record TreasureCityOptions(bool Enabled, int DailyEntries, IReadOnlyList<int> TicketMilestones);

internal sealed class TreasureCityRuleService(ITreasureCityContentSource content, IDungeonStructureRuleService layouts,
    ITownDefinitionSource towns, TreasureCityOptions options)
{
    internal const int DungeonId = 4107;
    private const int TownId = 2;
    internal const int ExchangeNpcId = 20061;
    internal const int ExchangeShopId = 1231;
    private const int WorldMapId = 14;
    private const byte ExchangeAreaId = 2;

    private TreasureCityDefinition? definition;

    public bool Enabled => options.Enabled;
    public int DailyEntries => options.DailyEntries;
    public int LastMilestone => options.TicketMilestones.LastOrDefault();
    public bool GrantsTicketAt(int clears) => options.TicketMilestones.Contains(clears);

    internal bool Supports(int dungeonId) => dungeonId == DungeonId;

    internal bool AcceptsEntryRequest(DungeonEntryContext context)
    {
        var intent = context.Facts.Intent;
        var selectedFromGate = intent.Kind == DungeonEntryIntentKind.Interactive
            || intent.Kind == DungeonEntryIntentKind.Directed && intent.DirectedDungeonId == context.DungeonId;
        return Supports(context.DungeonId) && context.RequestMode == 0 && context.PracticeMode == 0
            && !context.Facts.IsPractice && context.MirrorQuestId is null && selectedFromGate
            && context.Participants.Count == 1;
    }

    internal static bool IsEntryGate(TreasureCityDefinition content, CharacterPositionState? position) =>
        position is { TownId: TownId } && content.GateAreas.Contains(position.AreaId);

    public async ValueTask<TreasureCityDefinition?> DefinitionAsync(CancellationToken ct) =>
        definition ??= await content.ReadAsync(DungeonId, TownId, WorldMapId, ct).ConfigureAwait(false);

    public static bool CountsClearsOf(DungeonLayout layout) =>
        layout is { IsPractice: false, ConsumesFatigue: true, Mode.Kind: DungeonRunKind.Ordinary,
            Purpose.Kind: DungeonRunPurposeKind.Ordinary };

    public async ValueTask<bool> IsRecommendedAsync(int dungeonId, int level, CancellationToken ct) =>
        await layouts.GetDefinitionAsync(dungeonId, ct).ConfigureAwait(false) is { } dungeon
        && DungeonRecommendation.IsRecommended(dungeon, level);

    internal async ValueTask<TownNpcPlacement?> ReadExchangePlacementAsync(byte townId, byte areaId, CancellationToken ct)
    {
        if (!Enabled || !IsExchangeArea(townId, areaId)
            || (await towns.GetAsync(townId, ct).ConfigureAwait(false))?.AreaAt(areaId) is not { } area)
            return null;

        var path = area.MapPath.Replace('\\', '/');
        var split = path.LastIndexOf('/') + 1;
        foreach (var variant in new[] { path, path.Insert(split, "(r)"), path.Insert(split, "(f)") })
        {
            if ((await towns.GetNpcIdsAsync(variant, ct).ConfigureAwait(false)).Contains(ExchangeNpcId))
                return null;
        }

        return new(townId, areaId, new(560, 265) { NpcId = ExchangeNpcId }, FacesLeft: true);
    }

    internal static bool UsesExchangeShop(int npcId, int? shopId) => npcId == ExchangeNpcId || shopId == ExchangeShopId;

    internal static bool MatchesExchangeShop(int npcId, int? shopId) =>
        npcId == ExchangeNpcId && (shopId is null || shopId == ExchangeShopId);

    internal static bool IsExchangeArea(byte townId, byte areaId) => townId == TownId && areaId == ExchangeAreaId;

    public static bool IsRoomShop(int shopId) => shopId is >= 1226 and <= 1230;

    public static bool IsRoomMerchant(int npcId) => npcId is >= 1103 and <= 1107;
}
