using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

public sealed class SnorkelingRuleService(INpcShopDefinitionSource shops, IDungeonDefinitionSource dungeons,
    ITownDefinitionSource towns)
{
    internal async ValueTask<bool> HasDynamicNpcContentAsync(CancellationToken ct) =>
        (await towns.GetMapGeometryAsync(SnorkelingContent.SharkMapPath, ct).ConfigureAwait(false))?.NpcPositions is { } npcs
        && !npcs.Any(npc => npc.NpcId == SnorkelingContent.NpcId);

    internal static TownNpcPlacement? ShopPlacement(byte townId, byte areaId) =>
        SnorkelingContent.IsShopArea(townId, areaId)
            ? new(townId, areaId, new(SnorkelingContent.SharkX, SnorkelingContent.SharkY)
                { NpcId = SnorkelingContent.NpcId }, FacesLeft: true)
            : null;

    internal async ValueTask<ManagedEventAvailability> CheckContentAsync(int phase, CancellationToken ct)
    {
        try
        {
            if (!await HasDynamicNpcContentAsync(ct).ConfigureAwait(false))
                return new("浮潜需要已移除萌萌鲨静态点位的期次 PVF。");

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

    internal async ValueTask<bool> RecommendedAsync(int dungeonId, int level, CancellationToken ct) =>
        await dungeons.GetAsync(dungeonId, ct).ConfigureAwait(false) is { } dungeon
        && DungeonRecommendation.IsRecommended(dungeon, level);

    // Cumulative outfit-group weights in chn_snorkeling.evt, at equipment levels 1–4.
    internal static int Draw(int level, int roll) => level switch
    {
        0 => 0,
        1 => 1,
        2 => roll < 700 ? 1 : 2,
        3 => roll < 400 ? 1 : roll < 980 ? 2 : 3,
        4 => roll < 350 ? 1 : roll < 950 ? 2 : roll < 995 ? 3 : 4,
        _ => throw new ArgumentOutOfRangeException(nameof(level)),
    };
}
