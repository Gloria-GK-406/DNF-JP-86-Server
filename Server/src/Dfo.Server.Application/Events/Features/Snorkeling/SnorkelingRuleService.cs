using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Events;

public sealed class SnorkelingRuleService(INpcShopDefinitionSource shops, IDungeonDefinitionSource dungeons,
    ITownDefinitionSource towns)
{
    internal const int DrawRange = 1000;
    internal static readonly TimeSpan RewardMailLifetime = TimeSpan.FromDays(15);

    internal async ValueTask<ManagedEventAvailability> CheckContentAsync(int phase, CancellationToken ct)
    {
        try
        {
            if (!await HasNativeSharkAsync(SnorkelingContent.SharkRegularMapPath, ct).ConfigureAwait(false)
                || !await HasNativeSharkAsync(SnorkelingContent.SharkAlternateMapPath, ct).ConfigureAwait(false))
                return new("浮潜需要在两套赛丽亚房间地图均保留萌萌鲨静态点位的期次 PVF。");

            var shop = await shops.GetShopAsync(SnorkelingContent.NpcId, ct).ConfigureAwait(false);
            var upgrade = await shops.GetItemAsync(SnorkelingContent.UpgradeTicket, ct).ConfigureAwait(false);
            var ticketId = SnorkelingContent.ChanceTicket(phase);
            var ticket = await shops.GetItemAsync(ticketId, ct).ConfigureAwait(false);
            var mainOffer = phase switch { 1 => 490002428, 2 => 490002430, _ => 490002432 };
            if (shop?.ShopId == SnorkelingContent.ShopId && shop.Pages.Any(page => page.ItemIds.Contains(mainOffer))
                && shop.Pages.Any(page => page.ItemIds.Contains(ticketId))
                && upgrade?.Materials is [{ ItemId: var coral, Count: 4 }] && coral == SnorkelingContent.Coral(phase)
                && ticket is { IsReadable: true, GoldPrice: null,
                    Limit: { Scope: NpcShopLimitScope.Account, Count: 1, ResetsDaily: true },
                    Materials: [{ ItemId: var ticketCoral, Count: SnorkelingContent.ChanceTicketPrice }] }
                && ticketCoral == coral)
                return new(null);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            return new($"无法读取浮潜 PVF 配置：{error.Message}");
        }
        return new($"浮潜第 {phase} 期需要匹配的萌萌鲨货架和珊瑚兑换配置。");
    }

    private async ValueTask<bool> HasNativeSharkAsync(string map, CancellationToken ct) =>
        (await towns.GetMapGeometryAsync(map, ct).ConfigureAwait(false))?.NpcPositions
            ?.Count(npc => npc.NpcId == SnorkelingContent.NpcId) == 1;

    internal async ValueTask<bool> RecommendedAsync(int dungeonId, int level, CancellationToken ct) =>
        await dungeons.GetAsync(dungeonId, ct).ConfigureAwait(false) is { } dungeon
        && DungeonRecommendation.IsRecommended(dungeon, level);

    internal static bool IsShopNpc(int npcId) => npcId == SnorkelingContent.NpcId;

    internal static bool IsShopArea(byte townId, byte areaId) => (townId, areaId) switch
    {
        (1 or 2 or 3 or 4 or 5 or 17 or 19 or 20 or 21 or 22, 0) => true,
        (18 or 28, 1) => true,
        (9, 2) or (11 or 14, 3) or (6, 4) => true,
        _ => false,
    };

    internal static NpcShopPurchaseKey ScopePurchaseCounter(NpcShopPurchaseKey key, string season, int phase)
    {
        // The upgrade tiers span the season, and all chance-ticket templates share the daily limit.
        var chanceTicket = SnorkelingContent.IsChanceTicket(key.ItemId);
        var scope = chanceTicket || key.ItemId == SnorkelingContent.UpgradeTicket ? 0 : phase;
        return key with
        {
            ItemId = chanceTicket ? SnorkelingContent.ChanceTicket(1) : key.ItemId,
            Period = $"{season}:{scope}:{key.Period}",
        };
    }

    internal static SnorkelingProgress ForDay(SnorkelingProgress current, long gameDay) =>
        current.GameDay == gameDay ? current
            : current with { GameDay = gameDay, DivesToday = 0, RecommendedClears = 0, TicketUsed = false };

    internal static SnorkelingState Snapshot(SnorkelingProgress current) =>
        new(current.TotalDives, RemainingDives(current), current.RecommendedClears, current.DivesToday, current.EquipmentLevel);

    private static int RemainingDives(SnorkelingProgress current) =>
        Math.Clamp(2 + current.RecommendedClears / 2 + (current.TicketUsed ? 1 : 0) - current.DivesToday,
            0, SnorkelingContent.MaxDives);

    internal static SnorkelingProgress? AdvanceDive(SnorkelingProgress current) =>
        RemainingDives(current) == 0 ? null
            : current with { DivesToday = current.DivesToday + 1, TotalDives = checked(current.TotalDives + 1) };

    internal static SnorkelingProgress? AdvanceRecommendedClear(SnorkelingProgress current) =>
        current.RecommendedClears == SnorkelingContent.MaxDives ? null
            : current with { RecommendedClears = current.RecommendedClears + 1 };

    internal static (SnorkelingProgress Next, int Count) UseTicket(int phase, bool upgrade, int itemId, SnorkelingProgress current)
    {
        var expected = upgrade ? SnorkelingContent.UpgradeTicket : SnorkelingContent.ChanceTicket(phase);
        if (itemId != expected)
            throw new OpeningRejectedException(OpeningRejection.WrongItem, "Wrong snorkeling ticket for this action or phase.");
        if (upgrade ? current.EquipmentLevel >= SnorkelingContent.MaxEquipmentLevel : current.TicketUsed)
            throw new OpeningRejectedException(OpeningRejection.ItemUnusable, "Snorkeling ticket limit reached.");
        return (upgrade ? current with { EquipmentLevel = current.EquipmentLevel + 1 }
            : current with { TicketUsed = true }, 1);
    }

    internal static (SnorkelingCatch Catch, IReadOnlyList<ItemDeliveryGrant> Grants) DrawReward(
        int phase, int level, int totalDives, int roll)
    {
        // Cumulative outfit-group weights in chn_snorkeling.evt, at equipment levels 1–4.
        var caught = level switch
        {
            0 => SnorkelingCatch.Coral,
            1 => SnorkelingCatch.FirstFish,
            2 => roll < 700 ? SnorkelingCatch.FirstFish : SnorkelingCatch.SecondFish,
            3 => roll < 400 ? SnorkelingCatch.FirstFish : roll < 980 ? SnorkelingCatch.SecondFish : SnorkelingCatch.ThirdFish,
            4 => roll < 350 ? SnorkelingCatch.FirstFish : roll < 950 ? SnorkelingCatch.SecondFish
                : roll < 995 ? SnorkelingCatch.ThirdFish : SnorkelingCatch.FourthFish,
            _ => throw new ArgumentOutOfRangeException(nameof(level)),
        };
        ItemDeliveryGrant reward = caught switch
        {
            SnorkelingCatch.Coral => new(SnorkelingContent.Coral(phase), 3),
            SnorkelingCatch.FirstFish => new(490002350, 1),
            SnorkelingCatch.SecondFish => new(490002351, 1),
            SnorkelingCatch.ThirdFish => new(490002352, 1),
            SnorkelingCatch.FourthFish => new(490002353, 1),
            _ => throw new ArgumentOutOfRangeException(nameof(caught)),
        };
        return (caught, totalDives == SnorkelingContent.Milestone
            ? [reward, new(SnorkelingContent.MilestoneItem, 1)] : [reward]);
    }
}
