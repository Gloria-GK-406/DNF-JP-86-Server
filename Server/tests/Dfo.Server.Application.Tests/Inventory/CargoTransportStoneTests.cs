using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Mail;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.Tests.Mail;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Mail;
using Dfo.Server.Data.Networking;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.CargoTransport;
using Dfo.Server.Protocol.Game.Mailbox;
using Dfo.Server.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.Inventory;

public sealed class CargoTransportStoneTests
{
    private const int EquipmentStone = 10000706;
    private const int PetStone = 10007991;
    private const int Equipment = 101010340;
    private const int Pet = 63023;

    [SkippableFact]
    public async Task Item_use_recognizes_the_account_cargo_stones_declared_room()
    {
        using var host = Create();
        var itemUse = host.Services.GetRequiredService<ICharacterItemUseDomainService>();

        Assert.Equal(ItemUsability.Allowed,
            await itemUse.CanUseAsync(host.Session.CharacterId, EquipmentStone, default));
        MoveToTownArea(host, 1);
        Assert.Equal(ItemUsability.PlaceNotAllowed,
            await itemUse.CanUseAsync(host.Session.CharacterId, EquipmentStone, default));
    }

    [SkippableFact]
    public async Task Equipment_reaches_the_account_cargo_with_the_same_uid_and_core_once()
    {
        using var host = Create();
        await host.Seed(65, EquipmentStone, 2);
        var core = StackableItemCore.Create(1, Equipment, 777) with
        {
            Durability = 31, Attribute = 7, EnchantCardId = 54321, AmplifyValue = 27
        };
        await host.SeedCore(9, core);
        host.Sql("INSERT INTO account_cargo_state(account_id,selection_key) VALUES(1,1)");
        var original = (await Bag(host, BusinessInventorySpace.CarriedEquipment).GetAsync(0, default))!;

        await Task.WhenAll(Send(host, 7, "410009000000000000").AsTask(),
            Send(host, 7, "410009000000000000").AsTask());
        var response = Assert.Single(host.Sender.Messages.OfType<CargoTransportResponse>());
        Assert.Equal(Convert.FromHexString("01410009000100000000"), CargoTransportEncoder.EncodeBody(response));
        Assert.Equal(1, host.Count(EquipmentStone));
        Assert.Equal(0, host.Count(Equipment));
        Assert.Contains(host.Sender.Batches, EffectRequestTransport.IsStateReplay);

        await Send(host, 8, "410009000000000000");
        Assert.NotEqual(0, host.Sender.Messages.OfType<CargoTransportResponse>().Last().Error);
        Assert.Equal(1, host.Count(EquipmentStone));
        host.Select(2);
        WarehouseStorageTests.Bind(host);
        var received = Assert.Single(await Bag(host, BusinessInventorySpace.AccountCargo).GetAllAsync(default));
        Assert.Equal(original.ItemUid, received.ItemUid);
        Assert.Equal(core, received.Snapshot.ToCore());
    }

    [SkippableTheory]
    [InlineData("disabled", 19)]
    [InlineData("full", 4)]
    [InlineData("locked", 214)]
    [InlineData("sort-lock", 214)]
    [InlineData("trade-restriction", 17)]
    [InlineData("outside-seria", 7)]
    [InlineData("bad-mode", 7)]
    [InlineData("cost-unknown", 7)]
    public async Task Rejection_leaves_equipment_and_stone_in_place(string scenario, byte error)
    {
        using var host = Create();
        var stone = scenario == "cost-unknown" ? 10000705 : EquipmentStone;
        await host.Seed(65, stone, 1);
        var core = StackableItemCore.Create(1, Equipment, 777) with
        {
            EquipmentLockId = scenario == "locked" ? (byte)1 : (byte)0,
            SortLockFlag = scenario == "sort-lock" ? (byte)1 : (byte)0,
            TradeRestriction = scenario == "trade-restriction" ? (byte)1 : (byte)0,
        };
        await host.SeedCore(9, core);
        if (scenario != "disabled") host.Sql("INSERT INTO account_cargo_state(account_id,selection_key) VALUES(1,1)");
        if (scenario == "full")
            await WarehouseStorageTests.InTransaction(host, async () =>
            {
                var lifecycle = host.Services.GetRequiredService<IItemLifecycleDomainService>();
                await Bag(host, BusinessInventorySpace.AccountCargo).PutAsync(0,
                    await lifecycle.CreateAsync(ItemSnapshot.FromCore(core, false), default), default);
            });
        if (scenario == "outside-seria") MoveToTownArea(host, 1);

        await Send(host, 7, scenario == "bad-mode" ? "410009000200000000" : "410009000000000000");
        Assert.Equal(error, Assert.IsType<CargoTransportResponse>(Assert.Single(host.Sender.Messages)).Error);
        Assert.Equal(1, host.Count(stone));
        Assert.Equal(1, host.Count(Equipment));
        Assert.Equal(core, (await Bag(host, BusinessInventorySpace.CarriedEquipment).GetAsync(0, default))!.Snapshot.ToCore());
        Assert.Equal(scenario == "full" ? 1 : 0, host.Scalar("SELECT COUNT(*) FROM item_slots WHERE list_type=12"));
    }

    [SkippableFact]
    public async Task Failed_stone_debit_rolls_back_equipment_already_placed_in_cargo()
    {
        using var host = Create();
        await host.Seed(65, EquipmentStone, 1);
        await host.Seed(9, Equipment, 1, 1);
        host.Sql("INSERT INTO account_cargo_state(account_id,selection_key) VALUES(1,1)");
        host.Sql("CREATE TRIGGER refuse_stone BEFORE DELETE ON item_slots WHEN OLD.list_type=0 AND OLD.slot_index=65 BEGIN SELECT RAISE(ABORT,'forced'); END");
        var original = (await Bag(host, BusinessInventorySpace.CarriedEquipment).GetAsync(0, default))!;

        var error = await Assert.ThrowsAsync<SqliteException>(() => Send(host, 7, "410009000000000000").AsTask());
        Assert.Contains("forced", error.Message, StringComparison.Ordinal);
        Assert.Empty(host.Sender.Messages);
        Assert.Equal(1, host.Count(EquipmentStone));
        Assert.Empty(await Bag(host, BusinessInventorySpace.AccountCargo).GetAllAsync(default));
        Assert.Equal(original.ItemUid, (await Bag(host, BusinessInventorySpace.CarriedEquipment).GetAsync(0, default))!.ItemUid);
    }

    [SkippableTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Pet_mail_uses_the_visible_roster_position_and_preserves_custody_on_failure(bool fail)
    {
        using var host = Create();
        host.Sql("UPDATE characters SET slot_index=3 WHERE character_id=2");
        await host.Seed(65, PetStone, 1);
        var core = StackableItemCore.Create(5, Pet, 1);
        await host.SeedCore(3, core, InventoryContainerType.Pet);
        var bag = Bag(host, BusinessInventorySpace.CreatureInventory);
        var detail = new InventoryCreatureDetailState(77, 0, 123, 0, 0, 4, [65, 50, 49], 0);
        await WarehouseStorageTests.InTransaction(host, async () =>
            _ = await bag.UpdateAsync((await bag.GetAsync(3, default))!, item => item with { CreatureDetail = detail }, default));
        var original = (await bag.GetAsync(3, default))!;

        await Send(host, 7, "410003000103000000");
        Assert.Equal(17, Assert.Single(host.Sender.Messages.OfType<CargoTransportResponse>()).Error);
        Assert.Equal(1, host.Count(PetStone));
        if (fail)
        {
            host.Sql("CREATE TRIGGER refuse_pet_mail BEFORE INSERT ON mailbox_messages BEGIN SELECT RAISE(ABORT,'forced'); END");
            var error = await Assert.ThrowsAsync<SqliteException>(() => Send(host, 8, "410003000101000000").AsTask());
            Assert.Contains("forced", error.Message, StringComparison.Ordinal);
            Assert.Single(host.Sender.Messages.OfType<CargoTransportResponse>());
            Assert.Equal(1, host.Count(PetStone));
            Assert.Equal(original.ItemUid, (await bag.GetAsync(3, default))!.ItemUid);
            Assert.Equal(0, host.Scalar("SELECT COUNT(*) FROM mailbox_messages"));
            return;
        }
        await Send(host, 8, "410003000101000000");
        var response = host.Sender.Messages.OfType<CargoTransportResponse>().Last();
        Assert.Equal(Convert.FromHexString("01410003000000010001"), CargoTransportEncoder.EncodeBody(response));
        Assert.Equal(0, host.Count(PetStone));
        Assert.Null(await bag.GetAsync(3, default));
        await Send(host, 8, "410003000101000000");
        Assert.Equal(2, host.Sender.Messages.OfType<CargoTransportResponse>().Count());
        Assert.Contains(host.Sender.Batches, EffectRequestTransport.IsStateReplay);
        Assert.Equal(1, host.Scalar("SELECT COUNT(*) FROM mailbox_messages WHERE receiver_character_id=2"));
        host.Select(2);
        Bind(host);
        var mailbox = host.Services.GetRequiredService<IMailboxDomainService>();
        long attachmentId = 0;
        await WarehouseStorageTests.InTransaction(host, async () =>
        {
            var attachment = Assert.Single(Assert.Single(await mailbox.InboxAsync(new(2))).Attachments);
            Assert.Equal(original.ItemUid!.Value.Value, Assert.IsType<MailAsset.Equipment>(attachment.Asset).Identity.Value);
            attachmentId = attachment.Id;
        });
        await MailboxTestWire.Dispatch(host, new MailboxClaimRequest(GameMessageMetadata.Empty, MailboxIds.Attachment(attachmentId)));
        Assert.Equal(0, Assert.Single(host.Sender.Messages.OfType<MailboxClaimResponse>()).Error);
        var received = Assert.Single(await Bag(host, BusinessInventorySpace.CreatureInventory).GetAllAsync(default));
        Assert.Equal(original.ItemUid, received.ItemUid);
        var receivedDetail = Assert.IsType<InventoryCreatureDetailState>(received.Snapshot.CreatureDetail);
        Assert.Equal(detail.CreatureText, receivedDetail.CreatureText);
        Assert.Equal(detail, receivedDetail with { CreatureText = detail.CreatureText });
    }

    private static ShopFixture Create()
    {
        Skip.If(new PvfContentOptions().ResolveArchivePath() is null, "PVF_ARCHIVE_PATH is unavailable.");
        var host = new ShopFixture(services =>
        {
            services.AddSingleton<IItemPlacementDefinitionSource, PvfItemPlacementDefinitionSource>();
            services.AddSingleton<IItemUseRuleDefinitionSource, PvfItemUseRuleDefinitionSource>();
        }, useArchive: true);
        MoveToTownArea(host, 0);
        Bind(host);
        return host;
    }

    private static void MoveToTownArea(ShopFixture host, byte area)
    {
        var areas = host.Services.GetRequiredService<ITownAreaDomainService>();
        TestGameplay.Run(host.Services, () => areas.TransferExact(host.Session, new(1, 1, area),
            new CharacterPositionState(1, area, 474, 234, 0), sharesTownPresence: area != 0));
    }

    private static void Bind(ShopFixture host)
    {
        WarehouseStorageTests.Bind(host);
        var registry = host.Services.GetRequiredService<ICharacterContainerDomainService>();
        TestGameplay.Run(host.Services, () => registry.Register(host.Session.CharacterId,
            new PersistentItemContainer(ContainerId.ForCharacter(host.Session.CharacterId, InventoryContainerType.Pet),
                new(InventoryContainerType.Pet, 0), host.Services.GetRequiredService<IItemDomainStore>(),
                host.Services.GetRequiredService<IDomainTransactionAccessor>(),
                host.Services.GetRequiredService<IItemPlacementRuleService>(), host.Services.GetRequiredService<IItemSlotRuleService>())));
    }

    private static IBusinessItemContainer Bag(ShopFixture host, BusinessInventorySpace space) =>
        WarehouseStorageTests.Bag(host, space);

    private static ValueTask Send(ShopFixture host, ushort sequence, string body) =>
        EffectRequestTransport.SendRaw(host, new(1, 0x022E, 0, sequence), Convert.FromHexString(body));
}
