using Dfo.Server.Application.Events;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.ShopPurchaseCount;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.Inventory;

public sealed class CaptureAntonieShopTests
{
    [PvfTheory]
    [InlineData(false, 0, 100, NpcShopRejection.ShopUnavailable)]
    [InlineData(true, 1, 100, NpcShopRejection.ShopUnavailable)]
    [InlineData(true, 0, 99, NpcShopRejection.InsufficientMaterials)]
    [InlineData(true, 0, 100, NpcShopRejection.None)]
    public async Task Purchase_requires_an_open_activity_and_Seria_room_and_commits_the_material_charge(
        bool enabled, byte area, int held, NpcShopRejection expected)
    {
        const int npc = 3018, shopId = 104, egg = 10004568, reward = 10004537;
        using var shop = new ShopFixture(services =>
        {
            services.AddSingleton<ITownDefinitionSource, PvfTownDefinitionSource>();
            services.AddSingleton<IItemPlacementDefinitionSource, PvfItemPlacementDefinitionSource>();
            services.AddSingleton<PvfNpcShopDefinitionSource>();
        });
        var source = shop.Services.GetRequiredService<PvfNpcShopDefinitionSource>();
        var archiveShop = Assert.IsType<NpcShopDefinition>(await source.GetShopAsync(npc, default));
        // Shared dev still has an empty page. Exercise the restored stock when running against the candidate.
        shop.Content.Shops[npc] = archiveShop.Pages.Any(page => page.ItemIds.Count != 0)
            ? archiveShop : archiveShop with { Pages = [new(null, [reward])] };
        shop.Content.Items[reward] = Assert.IsType<NpcShopItemDefinition>(await source.GetItemAsync(reward, default));
        shop.Sql($$"""
            INSERT INTO event_configuration(event_id,revision,input) VALUES({{CaptureAntonieEvent.EventId}},1,
              '{"SeasonId":"permanent","Enabled":{{(enabled ? "true" : "false")}},"Title":"Antonie","ShortName":"Antonie","Description":"","StartNotice":"","EndNotice":"","StartsAt":"2026-09-01T00:00:00Z","EndsAt":"2026-10-01T00:00:00Z"}');
            """);
        TestGameplay.Run(shop.Services, () => shop.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>()
            .CrossInto(shop.Session, new TownAreaKey(1, 2, area), 10, 10, true));
        await shop.Seed(170, egg, held, 3);

        await shop.Services.GetRequiredService<INetworkMessageDispatcher>().DispatchAsync(new(shop.Connection),
            new ShopPurchaseCountRequest(new(1, GameProtocol.ShopPurchaseCountType, 0, 7), npc), default);
        var counts = Assert.Single(shop.Sender.Messages.OfType<ShopPurchaseCountResponse>()).Result;
        Assert.Equal(expected == NpcShopRejection.ShopUnavailable ? expected : NpcShopRejection.None, counts.Rejection);
        var result = await WholeBuy.Command(shop, reward, 1, shopId, npc);

        Assert.Equal(expected, result.Rejection);
        var purchased = expected == NpcShopRejection.None;
        Assert.Equal(purchased ? 1 : 0, shop.Count(reward));
        Assert.Equal(purchased ? 0 : held, shop.Count(egg));
        Assert.Equal(100000, shop.Gold);
    }
}
