using System.Buffers.Binary;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Application.Characters;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.Inventory;

public sealed class AvatarTreatmentTests
{
    private const int Box = 2660834;
    private const int RareBox = 2660452;
    private const int FreeBox = 10005806;
    private const int Fee = 10015553;
    private const int Hat = 101550547;
    private const int RareHat = 101550551;
    private const int Coat = 101500730;
    private const int Coral = 2660675;
    private const int Wash = 2660674;
    private const byte Source = 65;
    private const byte Target = 5;

    [SkippableTheory]
    [InlineData(Box, Hat, 4, 0)]
    [InlineData(RareBox, RareHat, 4, 65)]
    [InlineData(FreeBox, Hat, 4, 0)]
    [InlineData(Box, Coat, 3, 65)]
    public async Task Option_change_spends_one_box_and_preserves_shop_currency_on_use_and_replay(
        int item, int avatar, byte option, int shopCurrencyCount)
    {
        using var shop = await Prepare(item, avatar, shopCurrencyCount);
        var uid = AvatarUid(shop);
        var request = Option(item, avatar, option);
        await Send(shop, 0x01CC, request);

        Assert.Equal(new byte[] { 1, Target, 0, option }, shop.Sender.Outbound.Frames.First()[15..]);
        Assert.Equal(3, shop.Sender.Outbound.Frames.Count);
        var avatarDelta = shop.Sender.Outbound.Frames[2][15..];
        Assert.Equal(1, avatarDelta[0]);
        const int itemOffset = 3;
        Assert.Equal(0, avatarDelta[itemOffset + 0x0A]);
        Assert.Equal((ushort)option, BinaryPrimitives.ReadUInt16LittleEndian(avatarDelta.AsSpan(itemOffset + 0x0B)));
        Assert.Equal(1, shop.Count(item));
        Assert.Equal(shopCurrencyCount, shop.Count(Fee));
        var updated = await Read(shop);
        Assert.Equal(option, updated.Attribute);
        Assert.Equal(uid, updated.ItemUid!.Value.Value);
        Assert.Equal(12345, updated.InstanceValue);

        await Send(shop, 0x01CC, request);
        Assert.True(EffectRequestTransport.IsStateReplay(shop.Sender.Batches.Last()));
        Assert.Single(shop.Sender.Outbound.Frames, frame => frame[0] == 1);
        Assert.Equal(1, shop.Count(item));
        Assert.Equal(shopCurrencyCount, shop.Count(Fee));
        await ReenterAndVerify(shop, updated);
    }

    [SkippableTheory]
    [InlineData(40, false)]
    [InlineData(4, true)]
    public async Task Invalid_option_or_wrong_target_id_spends_nothing(byte option, bool wrongId)
    {
        using var shop = await Prepare(Box, Hat, 12);
        var original = await Read(shop);
        await Send(shop, 0x01CC, Option(Box, wrongId ? RareHat : Hat, option));

        Assert.Equal(new byte[] { 0, 0 }, Assert.Single(shop.Sender.Outbound.Frames)[15..]);
        Assert.Equal(2, shop.Count(Box));
        Assert.Equal(12, shop.Count(Fee));
        Assert.Equal(original.ToCore(), (await Read(shop)).ToCore());
    }

    [SkippableFact]
    public async Task Failure_updating_the_existing_avatar_rolls_back_taken_box_and_allows_retry()
    {
        using var shop = await Prepare(Box, Hat, 12);
        var original = await Read(shop);
        shop.Sql("CREATE TRIGGER refuse_treatment BEFORE UPDATE ON items WHEN OLD.avatar_jewel_socket IS NOT NULL "
            + "BEGIN SELECT RAISE(ABORT, 'forced avatar write failure'); END;");
        var request = Option(Box, Hat, 4);
        await Send(shop, 0x01CC, request);

        Assert.Equal(new byte[] { 0, 0 }, Assert.Single(shop.Sender.Outbound.Frames)[15..]);
        Assert.Equal(2, shop.Count(Box));
        Assert.Equal(12, shop.Count(Fee));
        Assert.Equal(original.ToCore(), (await Read(shop)).ToCore());

        shop.Sql("DROP TRIGGER refuse_treatment;");
        await Send(shop, 0x01CC, request);
        Assert.Equal(new byte[] { 1, Target, 0, 4 }, shop.Sender.Outbound.Frames[1][15..]);
        Assert.Equal(1, shop.Count(Box));
        Assert.Equal(12, shop.Count(Fee));
        Assert.Equal((byte)4, (await Read(shop)).Attribute);
    }

    [SkippableTheory]
    [InlineData(Coral, 0, 1)]
    [InlineData(Wash, 1, 0)]
    public async Task Concurrent_confirmations_apply_the_same_color_once_and_preserve_the_second_color(int dye, int initial, int color)
    {
        using var shop = await Prepare(dye, Coat);
        shop.Sql($"UPDATE items SET avatar_color1={initial}, avatar_color2=7 WHERE item_uid={AvatarUid(shop)}");
        var original = await Read(shop);
        byte[] request = [Source, 0, Target, 0];
        await Task.WhenAll(Send(shop, 0x01F3, request).AsTask(), Send(shop, 0x01F3, request, 8).AsTask());

        var acknowledgements = shop.Sender.Outbound.Frames.Where(frame => frame[0] == 1).ToArray();
        Assert.Equal(new byte[] { 1, Target, 0, 4, 0, 0, 0, (byte)color, 0, 7, 0 }, acknowledgements[0][15..]);
        Assert.Equal(new byte[] { 0, 0 }, acknowledgements[1][15..]);
        Assert.Equal(1, shop.Count(dye));
        var updated = await Read(shop);
        Assert.Equal(original.ItemUid, updated.ItemUid);
        Assert.Equal(original.ToCore(), updated.ToCore());
        Assert.Equal((ushort)color, updated.AvatarDetail!.Color1);
        Assert.Equal((ushort)7, updated.AvatarDetail.Color2);
        await ReenterAndVerify(shop, updated);

        var wornSlot = new BusinessSlot(BusinessInventorySpace.WornAvatar, 3);
        var move = await InventoryMoveTestAccess.MoveAsync(shop.Services, new InventoryMoveRequest(shop.Session.CharacterId,
            new(BusinessInventorySpace.Avatar, Target), 1, wornSlot) { Session = shop.Session });
        Assert.Equal(ItemMoveStatus.Moved, move.Status);
        var worn = await Read(shop, wornSlot);
        Assert.Equal(updated.ItemUid, worn.ItemUid);
        var appearance = Assert.Single(DrawnAppearance.Of([new(worn.ItemUid, 3, worn.ToCore(), worn.AvatarDetail)]));
        Assert.Equal(Coat, appearance.DisplayItemId);
        Assert.Equal(new byte[] { (byte)color, 0, 7, 0 }, appearance.ExpansionData);
    }

    [SkippableFact]
    public async Task A_rare_avatar_with_a_dye_tag_is_still_refused()
    {
        using var shop = await Prepare(Coral, RareHat);
        await Send(shop, 0x01F3, [Source, 0, Target, 0]);
        Assert.Equal(new byte[] { 0, 0 }, Assert.Single(shop.Sender.Outbound.Frames)[15..]);
        Assert.Equal(2, shop.Count(Coral));
        Assert.Equal(0, (await Read(shop)).AvatarDetail!.Color1);
    }

    private static async Task<ShopFixture> Prepare(int source, int avatar, int fee = 0)
    {
        Skip.If(new PvfContentOptions().ResolveArchivePath() is null, "PVF_ARCHIVE_PATH unavailable.");
        var shop = new ShopFixture(services =>
            services.AddSingleton<IItemPlacementDefinitionSource, PvfItemPlacementDefinitionSource>());
        try
        {
            shop.Sql("UPDATE characters SET job=0");
            RegisterAvatarContainer(shop);
            await shop.Seed(Source, source, 2);
            if (fee > 0) await shop.Seed(Source + 1, Fee, fee);
            await shop.SeedCore(Target, StackableItemCore.Create(8, avatar, 12345), InventoryContainerType.Avatar);
            return shop;
        }
        catch
        {
            shop.Dispose();
            throw;
        }
    }

    private static void RegisterAvatarContainer(ShopFixture shop) => TestGameplay.Run(shop.Services, () =>
        shop.Services.GetRequiredService<ICharacterContainerDomainService>().Register(shop.Session.CharacterId,
            new PersistentItemContainer(ContainerId.ForCharacter(shop.Session.CharacterId, InventoryContainerType.Avatar),
                new(InventoryContainerType.Avatar, 0), shop.Services.GetRequiredService<IItemDomainStore>(),
                shop.Services.GetRequiredService<IDomainTransactionAccessor>(), shop.Services.GetRequiredService<IItemPlacementRuleService>(),
                shop.Services.GetRequiredService<IItemSlotRuleService>())));

    private static async Task ReenterAndVerify(ShopFixture shop, ItemSnapshot expected)
    {
        TestGameplay.Run(shop.Services, () =>
            shop.Services.GetRequiredService<ICharacterContainerDomainService>().Clear(shop.Session.CharacterId));
        shop.Select(1);
        RegisterAvatarContainer(shop);
        var reloaded = await Read(shop);
        Assert.Equal(expected.ItemUid, reloaded.ItemUid);
        Assert.Equal(expected.ToCore(), reloaded.ToCore());
        Assert.Equal(expected.AvatarDetail!.Color1, reloaded.AvatarDetail!.Color1);
        Assert.Equal(expected.AvatarDetail.Color2, reloaded.AvatarDetail.Color2);
    }

    private static Task<ItemSnapshot> Read(ShopFixture shop, BusinessSlot? at = null) => TestGameplay.RunAsync(shop.Services, async () =>
    {
        var slot = shop.Services.GetRequiredService<IBusinessInventorySlotDomainService>().Get(shop.Session.CharacterId,
            at ?? new(BusinessInventorySpace.Avatar, Target));
        return (await slot.Container.GetAsync(slot.Slot.Index, default))!.Snapshot;
    });

    private static int AvatarUid(ShopFixture shop) => shop.Scalar(
        $"SELECT core_uid FROM item_slots WHERE owner_scope='character' AND owner_id=1 AND list_type=1 AND slot_index={Target}");

    private static byte[] Option(int source, int target, byte option)
    {
        var packet = new byte[13];
        BinaryPrimitives.WriteUInt16LittleEndian(packet, Source);
        BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(2), source);
        BinaryPrimitives.WriteUInt16LittleEndian(packet.AsSpan(6), Target);
        BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(8), target);
        packet[12] = option;
        return packet;
    }

    private static ValueTask Send(ShopFixture shop, ushort type, byte[] body, ushort sequence = 7) =>
        EffectRequestTransport.SendRaw(shop, new(1, type, 0, sequence), body);
}
