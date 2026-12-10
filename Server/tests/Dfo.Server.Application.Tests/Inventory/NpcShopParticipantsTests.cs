using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Application.Events;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.Inventory;

public sealed class NpcShopParticipantsTests
{
    private static readonly SelectedSessionIdentity Session = new(new AccountId(1), new CharacterId(10), new("shop"), 1, 10, 10011);
    private static readonly DateTimeOffset At = new(2026, 9, 8, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_key_registered_twice_fails_when_the_registry_is_built()
    {
        var npc = Assert.Throws<InvalidOperationException>(() =>
            new NpcShopParticipants([new Participant([7], []), new Participant([7], [])], [], []));
        Assert.Contains("NPC 7", npc.Message);
        var shop = Assert.Throws<InvalidOperationException>(() =>
            new NpcShopParticipants([new Participant([], [70]), new Participant([8], [70])], [], []));
        Assert.Contains("shop 70", shop.Message);
        Assert.Throws<InvalidOperationException>(() => new NpcShopParticipants([], [new Scope(7), new Scope(7)], []));
        Assert.Throws<InvalidOperationException>(() => new NpcShopParticipants([], [], [new Price(7, 70), new Price(7, 70)]));
    }

    [Fact]
    public async Task A_visit_reaches_the_owner_of_its_npc_and_of_its_shop_and_each_must_admit()
    {
        var npcOwner = new Participant([7], []);
        var shopOwner = new Participant([], [70]);
        var registry = new NpcShopParticipants([npcOwner, shopOwner], [], []);

        Assert.True(await registry.AdmitsAsync(new(Session, 1, 1, At), default));
        Assert.Empty(npcOwner.Visits);
        Assert.Empty(shopOwner.Visits);

        shopOwner.Admits = false;
        Assert.True(await registry.AdmitsAsync(new(Session, 7, null, At), default));
        Assert.False(await registry.AdmitsAsync(new(Session, 7, 70, At), default));
        Assert.False(await registry.AdmitsAsync(new(Session, 1, 70, At), default));
        Assert.Equal(2, npcOwner.Visits.Count);
        Assert.Equal(2, shopOwner.Visits.Count);
    }

    [Fact]
    public async Task An_owner_of_both_the_npc_and_the_shop_is_asked_once()
    {
        var owner = new Participant([7], [70]);
        var registry = new NpcShopParticipants([owner], [], []);

        Assert.True(await registry.AdmitsAsync(new(Session, 7, 70, At), default));
        Assert.Single(owner.Visits);
    }

    [Fact]
    public async Task Stale_refusal_counter_scope_and_alternative_currency_follow_their_keys()
    {
        var registry = new NpcShopParticipants([new Participant([7], []) { RefusesStale = true }], [new Scope(7)],
            [new Price(7, 70)]);

        Assert.True(registry.RefusesStaleRequests(7));
        Assert.False(registry.RefusesStaleRequests(8));
        var key = new NpcShopPurchaseKey("account", 1, 7, 100, "p");
        Assert.Equal("scoped", (await registry.ScopeAsync(key, default)).Period);
        var other = key with { NpcId = 8 };
        Assert.Equal("p", (await registry.ScopeAsync(other, default)).Period);
        Assert.Equal(1001, registry.AlternativeMaterial(7, 70, 1000));
        Assert.Null(registry.AlternativeMaterial(7, 71, 1000));
    }

    [Fact]
    public async Task Mahjong_count_queries_follow_the_same_admission_as_its_purchases()
    {
        using var shop = new ShopFixture();
        shop.Content.Shops[MahjongRuleService.TableNpc] = new(MahjongRuleService.TableNpc, 1236, [new(null, [4000])]);
        var shops = shop.Services.GetRequiredService<INpcShopDomainService>();

        var purchase = await WholeBuy.Command(shop, 4000, 1, 1236, MahjongRuleService.TableNpc);
        var counts = await shops.PurchaseCountsAsync(shop.Session, MahjongRuleService.TableNpc, shop.Clock.GetUtcNow(), default);
        var ordinary = await shops.PurchaseCountsAsync(shop.Session, 2, shop.Clock.GetUtcNow(), default);

        Assert.Equal(NpcShopRejection.ShopUnavailable, purchase.Rejection);
        Assert.Equal(NpcShopRejection.ShopUnavailable, counts.Rejection);
        Assert.Equal(NpcShopRejection.None, ordinary.Rejection);
    }

    private sealed class Participant(int[] npcIds, int[] shopIds) : INpcShopParticipant
    {
        public bool Admits { get; set; } = true;
        public bool RefusesStale { get; init; }
        public List<NpcShopVisit> Visits { get; } = [];
        public IReadOnlyCollection<int> NpcIds => npcIds;
        public IReadOnlyCollection<int> ShopIds => shopIds;
        public bool RefusesStaleRequests => RefusesStale;

        public ValueTask<bool> AdmitsAsync(NpcShopVisit visit, CancellationToken ct)
        {
            Visits.Add(visit);
            return ValueTask.FromResult(Admits);
        }
    }

    private sealed class Scope(int npcId) : INpcShopCounterScope
    {
        public int NpcId => npcId;
        public ValueTask<NpcShopPurchaseKey> ScopeAsync(NpcShopPurchaseKey key, CancellationToken ct) =>
            ValueTask.FromResult(key with { Period = "scoped" });
    }

    private sealed class Price(int npcId, int shopId) : INpcShopPriceContribution
    {
        public int NpcId => npcId;
        public int ShopId => shopId;
        public int? AlternativeMaterial(int materialItemId) => materialItemId == 1000 ? 1001 : null;
    }
}
