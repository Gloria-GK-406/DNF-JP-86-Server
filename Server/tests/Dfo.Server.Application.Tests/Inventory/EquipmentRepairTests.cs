using System.Buffers.Binary;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Protocol.Game.RepairItem;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Testing;

namespace Dfo.Server.Application.Tests.Inventory;

public sealed class EquipmentRepairTests
{
    private const int RepairPotion = 10015551;

    [Theory]
    [InlineData(0xA0, 7, 113)]
    [InlineData(0xA1, 0, 226)]
    [InlineData(0xA1, 7, 226)]
    public async Task Repair_quote_uses_attribute_reinforcement_and_preserves_independent_enchant_count(
        byte attribute, byte enchantUpgrade, int expectedCost)
    {
        using var shop = Fixture();
        await shop.SeedCore(12, Piece(0) with { Attribute = attribute, EnchantUpgradeCount = enchantUpgrade },
            InventoryContainerType.Equipment);

        await Repair(shop, InventoryContainerType.Equipment, 12);

        Assert.Equal(100000 - expectedCost, shop.Gold);
        Assert.Equal((ushort)45, await shop.Durability(InventoryContainerType.Equipment, 12));
        var stored = shop.StoredCore(12, InventoryContainerType.Equipment);
        Assert.Equal(attribute, stored[9]);
        Assert.Equal(enchantUpgrade, stored[17]);
        Assert.Equal((byte)0, Assert.IsType<RepairItemResponse>(Assert.Single(shop.Sender.Messages)).ErrorCode);
    }

    [Fact]
    public async Task Equipped_piece_costs_113_and_ack_observes_committed_gold_and_durability()
    {
        using var shop = Fixture();
        await shop.SeedCore(12, Piece(0), InventoryContainerType.Equipment);
        shop.Sender.BeforeSend = () =>
        {
            Assert.Equal(99887, shop.Gold);
            Assert.Equal((ushort)45, shop.Durability(InventoryContainerType.Equipment, 12).AsTask().GetAwaiter().GetResult());
        };
        await Repair(shop, InventoryContainerType.Equipment, 12);
        var ack = Assert.IsType<RepairItemResponse>(Assert.Single(shop.Sender.Messages));
        Assert.Equal((99887, InventoryContainerType.Equipment, 12),
            (ack.Gold, ack.Slot!.Value.Space, ack.Slot.Value.Index));
    }

    [PvfTheory]
    [InlineData(100330502)]
    [InlineData(100330538)]
    public async Task Single_repair_restores_a_growth_short_sword_from_the_archive(int itemId)
    {
        const short slot = 36;
        using var shop = new ShopFixture(services =>
            services.AddSingleton<IItemPlacementDefinitionSource, PvfItemPlacementDefinitionSource>());
        await shop.SeedCore(slot, StackableItemCore.Create(1, itemId, 1234) with { Durability = 33 });
        var expectedCore = shop.StoredCore(slot);
        BinaryPrimitives.WriteUInt16LittleEndian(expectedCore.AsSpan(10), 35);

        await Repair(shop, InventoryContainerType.Main, slot);
        var ack = Assert.IsType<RepairItemResponse>(Assert.Single(shop.Sender.Messages));
        Assert.Equal((byte)0, ack.ErrorCode);
        Assert.Equal((99997, InventoryContainerType.Main, (int)slot),
            (ack.Gold, ack.Slot!.Value.Space, ack.Slot.Value.Index));
        Assert.Equal(99997, shop.Gold);
        Assert.Equal(expectedCore, shop.StoredCore(slot));

        await Repair(shop, InventoryContainerType.Main, slot);
        Assert.Equal((byte)0, Assert.IsType<RepairItemResponse>(shop.Sender.Messages.Last()).ErrorCode);
        Assert.Equal(99997, shop.Gold);
        Assert.Equal(expectedCore, shop.StoredCore(slot));
    }

    [Fact]
    public async Task All_repair_prices_equipment_and_quick_slots_then_returns_one_ack()
    {
        using var shop = Fixture();
        await shop.SeedCore(12, Piece(0), InventoryContainerType.Equipment);
        await shop.SeedCore(3, Piece(0));
        await Repair(shop, InventoryContainerType.Main, -1);
        Assert.Equal(99774, shop.Gold);
        Assert.Equal((ushort)45, await shop.Durability(InventoryContainerType.Equipment, 12));
        Assert.Equal((ushort)45, await shop.Durability(InventoryContainerType.Main, 3));
        Assert.Null(Assert.IsType<RepairItemResponse>(Assert.Single(shop.Sender.Messages)).Slot);
    }

    [Fact]
    public async Task Repair_potion_matches_the_a21_quote_consumes_once_and_refreshes_the_bag()
    {
        using var shop = Fixture();
        await SeedRepairPotion(shop, 1_000_000, 12);
        var request = Assert.IsType<RepairItemRequest>(await RepairWire.Send(shop, "all", materialSlot: 7, sequence: 28));
        Assert.Equal("AB2549A50CA0FEFE9DA0C29FBEF4EA43CB40F3CF8657AC4BD8875DF94B276FA6", request.Metadata.FullBodySha256);
        Assert.Equal(913744, shop.Gold);
        Assert.Equal(1, shop.Count(RepairPotion));
        Assert.Equal((ushort)45, await shop.Durability(InventoryContainerType.Equipment, 12));
        Assert.Equal((ushort)22, await shop.Durability(InventoryContainerType.Main, 9));
        Assert.Collection(shop.Sender.Messages,
            message => Assert.Equal(1, Assert.Single(Assert.IsType<Dfo.Server.Protocol.Game.InventoryDeltaMessage>(message).Items).Core.Value),
            message =>
            {
                var ack = Assert.IsType<RepairItemResponse>(message);
                Assert.Equal(913744, ack.Gold);
                Assert.Null(ack.Slot);
            },
            message =>
            {
                var bag = Assert.Single(Assert.IsType<Dfo.Server.Protocol.Game.InventoryDeltaMessage>(message).Items);
                Assert.Equal((9, (ushort)22), (bag.SlotIndex, bag.Core.Durability));
            });

        await RepairWire.Send(shop, "all", materialSlot: 7, sequence: 28);
        await RepairWire.Send(shop, "all", materialSlot: 7, sequence: 29);
        Assert.Equal(913744, shop.Gold);
        Assert.Equal(1, shop.Count(RepairPotion));
        Assert.Equal(new byte[] { 0, 4 }, shop.Sender.Messages.OfType<RepairItemResponse>().Select(x => x.ErrorCode));
    }

    [Theory]
    [InlineData(86255, 12, 10)]
    [InlineData(1_000_000, 45, 4)]
    public async Task Repair_potion_preserves_items_and_gold_when_repair_is_refused(int gold, ushort durability, byte error)
    {
        using var shop = Fixture();
        await SeedRepairPotion(shop, gold, durability);
        await RepairWire.Send(shop, "all", materialSlot: 7);
        Assert.Equal(gold, shop.Gold);
        Assert.Equal(2, shop.Count(RepairPotion));
        Assert.Equal(durability, await shop.Durability(InventoryContainerType.Equipment, 12));
        Assert.Equal((ushort)22, await shop.Durability(InventoryContainerType.Main, 9));
        Assert.Equal(error, Assert.IsType<RepairItemResponse>(Assert.Single(shop.Sender.Messages)).ErrorCode);
    }

    [Fact]
    public async Task Repair_potion_rolls_back_gold_and_material_when_repair_commit_fails()
    {
        using var shop = Fixture();
        await SeedRepairPotion(shop, 1_000_000, 12);
        shop.Sql("CREATE TRIGGER refuse_potion_repair BEFORE UPDATE OF item_core ON items WHEN substr(hex(OLD.item_core),3,8)='974B0506' BEGIN SELECT RAISE(ABORT,'repair failed'); END;");
        await Assert.ThrowsAsync<SqliteException>(() => RepairWire.Send(shop, "all", materialSlot: 7).AsTask());
        Assert.Equal(1_000_000, shop.Gold);
        Assert.Equal(2, shop.Count(RepairPotion));
        Assert.Equal((ushort)12, await shop.Durability(InventoryContainerType.Equipment, 12));
        Assert.Empty(shop.Sender.Messages);
    }

    private static async Task SeedRepairPotion(ShopFixture shop, int gold, ushort durability)
    {
        await shop.Seed(7, RepairPotion, 2);
        await shop.SeedCore(12, StackableItemCore.Create(1, 101010327, 12345) with { Durability = durability },
            InventoryContainerType.Equipment);
        await shop.SeedCore(9, StackableItemCore.Create(1, 27600, 12346) with { Durability = 22 });
        shop.Sql($"UPDATE character_stats SET carried_gold={gold} WHERE character_id=1");
    }

    [Fact]
    public async Task All_repair_treats_a_nondurable_equipment_as_a_zero_cost_unchanged_piece()
    {
        using var shop = Fixture();
        await shop.SeedCore(12, Piece(0), InventoryContainerType.Equipment);
        await shop.SeedCore(20, StackableItemCore.Create(1, 100310669, 4321), InventoryContainerType.Equipment);
        await Repair(shop, InventoryContainerType.Main, -1);
        Assert.Equal(99887, shop.Gold);
        Assert.Equal((ushort)45, await shop.Durability(InventoryContainerType.Equipment, 12));
        Assert.Equal((ushort)0, await shop.Durability(InventoryContainerType.Equipment, 20));
        Assert.Equal(99887, Assert.IsType<RepairItemResponse>(Assert.Single(shop.Sender.Messages)).Gold);
    }

    [Fact]
    public async Task Single_nondurable_repair_consumes_zero_and_does_not_write_the_item()
    {
        using var shop = Fixture();
        await shop.SeedCore(20, StackableItemCore.Create(1, 100310669, 4321), InventoryContainerType.Equipment);
        shop.Sql("CREATE TRIGGER refuse_item_write BEFORE UPDATE OF item_core ON items BEGIN SELECT RAISE(ABORT,'unexpected item write'); END;");
        await Repair(shop, InventoryContainerType.Equipment, 20);
        Assert.Equal(100000, shop.Gold);
        Assert.Equal((ushort)0, await shop.Durability(InventoryContainerType.Equipment, 20));
        var ack = Assert.IsType<RepairItemResponse>(Assert.Single(shop.Sender.Messages));
        Assert.Equal((100000, 20), (ack.Gold, ack.Slot!.Value.Index));
    }

    [Fact]
    public async Task Insufficient_gold_leaves_all_durability_untouched()
    {
        using var shop = Fixture();
        await shop.SeedCore(12, Piece(0), InventoryContainerType.Equipment);
        await shop.SeedCore(3, Piece(0));
        shop.Sql("UPDATE character_stats SET carried_gold=200 WHERE character_id=1");
        await Repair(shop, InventoryContainerType.Main, -1);
        Assert.Equal(200, shop.Gold);
        Assert.Equal((ushort)0, await shop.Durability(InventoryContainerType.Equipment, 12));
        Assert.Equal((ushort)0, await shop.Durability(InventoryContainerType.Main, 3));
        Assert.Equal(10, Assert.IsType<RepairItemResponse>(Assert.Single(shop.Sender.Messages)).ErrorCode);
    }

    [Fact]
    public async Task Failed_item_commit_rolls_back_gold_and_emits_no_ack()
    {
        using var shop = Fixture();
        await shop.SeedCore(12, Piece(0), InventoryContainerType.Equipment);
        shop.Sql("CREATE TRIGGER refuse_repair BEFORE UPDATE OF item_core ON items BEGIN SELECT RAISE(ABORT,'test repair failure'); END;");
        await Assert.ThrowsAsync<SqliteException>(() => Repair(shop, InventoryContainerType.Equipment, 12).AsTask());
        Assert.Equal(100000, shop.Gold);
        Assert.Equal((ushort)0, await shop.Durability(InventoryContainerType.Equipment, 12));
        Assert.Empty(shop.Sender.Messages);
    }

    [Fact]
    public async Task Unsupported_variant_does_not_charge_or_repair()
    {
        using var shop = Fixture();
        await shop.SeedCore(12, Piece(0), InventoryContainerType.Equipment);
        await RepairWire.Send(shop, "single", quick: 1);
        Assert.Equal(100000, shop.Gold);
        Assert.Equal((ushort)0, await shop.Durability(InventoryContainerType.Equipment, 12));
        Assert.NotEqual(0, Assert.IsType<RepairItemResponse>(Assert.Single(shop.Sender.Messages)).ErrorCode);
    }

    [Fact]
    public async Task Structurally_mapped_pet_equipment_is_not_a_repair_target()
    {
        using var shop = Fixture();
        await shop.SeedCore(140, Piece(0), InventoryContainerType.Pet);

        await Repair(shop, InventoryContainerType.Pet, 140);

        Assert.Equal(100000, shop.Gold);
        Assert.Equal((ushort)0, await shop.Durability(InventoryContainerType.Pet, 140));
        Assert.Equal(10,
            Assert.IsType<RepairItemResponse>(Assert.Single(shop.Sender.Messages)).ErrorCode);
    }

    [Fact]
    public async Task Replaced_character_session_cannot_repair_its_old_equipment()
    {
        using var shop = Fixture();
        await shop.SeedCore(12, Piece(0), InventoryContainerType.Equipment);
        var old = shop.Session;
        shop.Select(2);
        var result = await TestGameplay.RunAsync(shop.Services, async () =>
        {
            await using var tx = shop.Services.GetRequiredService<Dfo.Server.Application.Transactions.DomainTransactionScope>().Begin();
            var value = await shop.Services.GetRequiredService<Dfo.Server.Abstractions.Inventory.IEquipmentRepairDomainService>().RepairAsync(
                old, new BusinessSlot(BusinessInventorySpace.WornEquipment, 1), default);
            await tx.CommitAsync(default);
            return value;
        });
        Assert.Equal(EquipmentRepairRejection.NoSession, result.Rejection);
        Assert.Equal(100000, shop.Scalar("SELECT carried_gold FROM character_stats WHERE character_id=1"));
        Assert.Empty(shop.Sender.Messages);
    }

    private static ShopFixture Fixture() => new(services =>
        {
        services.AddSingleton<IEquipmentRepairDefinitionSource>(new Prices());
        services.AddSingleton<IPremiumServiceDefinitionSource>(new PremiumRules());
        services.AddSingleton<IItemPlacementDefinitionSource, RepairFixturePlacement>();
        services.AddSingleton<IItemUseRuleDefinitionSource>(new FakeItemUseRules((RepairPotion,
            new(true, 0, 0, 1, ItemJobRestriction.Any, ItemPlaceRestriction.Anywhere, Action: "[repair equipment]"))));
    });

    private sealed class RepairFixturePlacement : IItemPlacementDefinitionSource
    {
        private readonly NpcShopTestContent defaultPlacement = new();

        public ValueTask<ItemPlacement?> GetAsync(int itemId, CancellationToken ct) =>
            itemId is 101010327 or 27600
                ? ValueTask.FromResult<ItemPlacement?>(new(1, 1, new(BusinessInventorySpace.CarriedEquipment, 0, 55))
                    { WorldClass = ItemWorldClass.Equipment })
                : defaultPlacement.GetAsync(itemId, ct);
    }

    private static InventoryItemCoreState Piece(ushort durability) =>
        StackableItemCore.Create(1, 3000, 1234) with { Durability = durability };

    private static async ValueTask Repair(ShopFixture shop, InventoryContainerType container, short slot) =>
        _ = await RepairWire.Send(shop, slot == -1 ? container == InventoryContainerType.PersonalCargo ? "personal-all" : "all" : "single", container, slot);

    private sealed class PremiumRules : IPremiumServiceDefinitionSource
    {
        public IReadOnlyList<int> ReadQuestHelperMinimumDropRates() => new[] { 100, 70, 30 };
        public DoublePotRules ReadDoublePotRules() => new(8, new HashSet<int>());
        public IReadOnlyList<int> ReadGrowthBossEquipmentBonusPercents() => new[] {20, 23, 27, 30};
        public double ReadBlackDiamondExperienceBonusRate() => .05;
        public double ReadGrowthExperienceBonusRate() => 0.2;
        public PremiumContractLevels ReadContractLevels() => new(5, 10);
        public int ReadFreeWeaknessDailyLimit() => 10;
        public int ReadFreeGoldCardDailyLimit() => 10;
        public int ReadDungeonBuffDailyLimit() => 10;
        public int ReadAutoRepairDailyLimit() => 6;
    }

    private static async ValueTask AutoRepair(ShopFixture shop) =>
        _ = await RepairWire.Send(shop, "auto");

    [Fact]
    public async Task Automatic_repair_is_free_repairs_worn_and_quick_slots_once_and_preserves_bag()
    {
        using var shop = Fixture();
        shop.Sql("INSERT INTO account_premiums(account_id,premium_type,end_time) VALUES(1,586,4000000000)");
        await shop.SeedCore(12, Piece(0), InventoryContainerType.Equipment);
        await shop.SeedCore(14, Piece(20), InventoryContainerType.Equipment);
        await shop.SeedCore(3, Piece(0));
        await shop.SeedCore(9, Piece(7));
        await AutoRepair(shop);
        Assert.Equal(100000, shop.Gold);
        Assert.Equal((ushort)45, await shop.Durability(InventoryContainerType.Equipment, 12));
        Assert.Equal((ushort)45, await shop.Durability(InventoryContainerType.Equipment, 14));
        Assert.Equal((ushort)45, await shop.Durability(InventoryContainerType.Main, 3));
        Assert.Equal((ushort)7, await shop.Durability(InventoryContainerType.Main, 9));
        Assert.Equal(1, shop.Scalar("SELECT value FROM character_daily_counters WHERE counter_key='premium_auto_repair_used'"));
        Assert.IsType<RepairItemResponse>(shop.Sender.Messages[0]);
        Assert.Equal("PremiumServiceStateMessage", shop.Sender.Messages[1].GetType().Name);
        await AutoRepair(shop);
        Assert.Equal(4, Assert.IsType<RepairItemResponse>(shop.Sender.Messages.Last()).ErrorCode);
        Assert.Equal(1, shop.Scalar("SELECT value FROM character_daily_counters WHERE counter_key='premium_auto_repair_used'"));
    }

    [Fact]
    public async Task Automatic_repair_rejects_without_broken_equipment_or_valid_subscription()
    {
        using var shop = Fixture();
        await shop.SeedCore(12, Piece(0), InventoryContainerType.Equipment);
        await AutoRepair(shop);
        Assert.Equal(4, Assert.IsType<RepairItemResponse>(shop.Sender.Messages.Last()).ErrorCode);
        Assert.Equal((ushort)0, await shop.Durability(InventoryContainerType.Equipment, 12));
        shop.Sql("INSERT INTO account_premiums(account_id,premium_type,end_time) VALUES(1,586,1)");
        await AutoRepair(shop);
        Assert.Equal(0, shop.Scalar("SELECT COUNT(*) FROM character_daily_counters"));
        shop.Sql("UPDATE account_premiums SET end_time=4000000000");
        await shop.SeedCore(12, Piece(1), InventoryContainerType.Equipment);
        await AutoRepair(shop);
        Assert.Equal((ushort)1, await shop.Durability(InventoryContainerType.Equipment, 12));
        Assert.Equal(0, shop.Scalar("SELECT COUNT(*) FROM character_daily_counters"));
        Assert.Equal(100000, shop.Gold);
    }

    [Fact]
    public async Task Sixth_auto_repair_succeeds_seventh_is_rejected_and_next_period_recovers_quota()
    {
        using var shop = Fixture();
        shop.Sql("INSERT INTO account_premiums(account_id,premium_type,end_time) VALUES(1,586,4000000000)");
        for (var i = 1; i <= 6; i++)
        {
            await shop.SeedCore(12, Piece(0), InventoryContainerType.Equipment);
            await AutoRepair(shop);
            Assert.Equal(i, shop.Scalar("SELECT value FROM character_daily_counters WHERE counter_key='premium_auto_repair_used'"));
        }
        await shop.SeedCore(12, Piece(0), InventoryContainerType.Equipment);
        await AutoRepair(shop);
        Assert.Equal(0x73, Assert.IsType<RepairItemResponse>(shop.Sender.Messages.Last()).ErrorCode);
        Assert.Equal((ushort)0, await shop.Durability(InventoryContainerType.Equipment, 12));
        shop.Clock.Advance(TimeSpan.FromDays(1));
        await AutoRepair(shop);
        Assert.Equal((ushort)45, await shop.Durability(InventoryContainerType.Equipment, 12));
        Assert.Equal(1, shop.Scalar("SELECT value FROM character_daily_counters WHERE counter_key='premium_auto_repair_used'"));
    }

    [Fact]
    public async Task Auto_repair_write_failure_rolls_back_usage_and_durability()
    {
        using var shop = Fixture();
        shop.Sql("INSERT INTO account_premiums(account_id,premium_type,end_time) VALUES(1,586,4000000000)");
        await shop.SeedCore(12, Piece(0), InventoryContainerType.Equipment);
        shop.Sql("CREATE TRIGGER refuse_repair BEFORE UPDATE OF item_core ON items BEGIN SELECT RAISE(ABORT,'auto repair failure'); END;");
        await Assert.ThrowsAsync<SqliteException>(() => AutoRepair(shop).AsTask());
        Assert.Equal(0, shop.Scalar("SELECT COUNT(*) FROM character_daily_counters"));
        Assert.Equal((ushort)0, await shop.Durability(InventoryContainerType.Equipment, 12));
        Assert.Equal(100000, shop.Gold);
        Assert.Empty(shop.Sender.Messages);
    }

    [Fact]
    public async Task Concurrent_automatic_requests_consume_one_use_and_do_not_share_character_quota()
    {
        using var shop = Fixture();
        shop.Sql("INSERT INTO account_premiums(account_id,premium_type,end_time) VALUES(1,586,4000000000)");
        await shop.SeedCore(12, Piece(0), InventoryContainerType.Equipment);
        await Task.WhenAll(AutoRepair(shop).AsTask(), AutoRepair(shop).AsTask());
        Assert.Equal(1, shop.Scalar("SELECT value FROM character_daily_counters WHERE character_id=1 AND counter_key='premium_auto_repair_used'"));
        Assert.Equal((ushort)45, await shop.Durability(InventoryContainerType.Equipment, 12));
        shop.Select(2);
        await shop.SeedCore(12, Piece(0), InventoryContainerType.Equipment);
        await AutoRepair(shop);
        Assert.Equal(1, shop.Scalar("SELECT value FROM character_daily_counters WHERE character_id=2 AND counter_key='premium_auto_repair_used'"));
    }

    private sealed class Prices : IEquipmentRepairDefinitionSource
    {
        public ValueTask<EquipmentRepairDefinition?> GetAsync(int itemId, CancellationToken ct) =>
            ValueTask.FromResult<EquipmentRepairDefinition?>(itemId switch
            {
                3000 => new(1680, 3, 45),
                101010327 => new(145600, 91, 45),
                27600 => new(560, 1, 45),
                100310669 => new(0, 7, 0),
                _ => null,
            });

        public ValueTask<(float CostRate, IReadOnlyList<float> UpgradeRates)?> RatesAsync(CancellationToken ct) =>
            ValueTask.FromResult<(float, IReadOnlyList<float>)?>((0.08415f, new float[] { 1, 2 }));
    }
}
