using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;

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
