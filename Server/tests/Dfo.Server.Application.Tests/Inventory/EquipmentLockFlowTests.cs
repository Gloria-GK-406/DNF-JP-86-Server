using System.Buffers.Binary;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.EquipmentLocks;
using Dfo.Server.Protocol.Game.SellItem;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.Inventory;

public sealed class EquipmentLockFlowTests
{
    [Fact]
    public async Task Native_requests_hold_the_same_equipment_locked_until_its_deadline_at_the_current_slot()
    {
        using var fixture = new ShopFixture();
        await fixture.SeedCore(9, StackableItemCore.Create(1, 3000, 1234) with { SortLockFlag = 1 });
        var uid = ReadUid(fixture, 9);

        await Send(fixture, 0x010B);
        AssertFrame(fixture, 1, 0x010B, [1, 0, 9, 0]);
        var state = Assert.Single(await Snapshot(fixture));
        Assert.Equal((9, (byte)1, 0), (state.SlotIndex, state.State, state.RemainingSeconds));

        await SellWire.Sell(fixture, 9, 1, InventoryContainerType.Main, 2, null);
        Assert.Equal(0xd6, Assert.IsType<SellItemResponse>(fixture.Sender.Messages.Last()).ErrorCode);
        Assert.Equal(uid, ReadUid(fixture, 9));

        var initialDeadline = fixture.Clock.GetUtcNow().AddDays(3);
        await Send(fixture, 0x010C);
        AssertFrame(fixture, 1, 0x010C, Convert.FromHexString("0100090080F40300"));
        fixture.Clock.Advance(TimeSpan.FromSeconds(10));
        await Send(fixture, 0x010C);
        Assert.Equal(259190, BinaryPrimitives.ReadInt32LittleEndian(fixture.Sender.Outbound.Frames.Last().AsSpan(19)));
        state = Assert.Single(await Snapshot(fixture));
        Assert.Equal(((byte)2, 259190), (state.State, state.RemainingSeconds));

        await Send(fixture, 0x010D);
        AssertFrame(fixture, 1, 0x010D, [1, 0, 9, 0]);
        fixture.Clock.Advance(initialDeadline - fixture.Clock.GetUtcNow());
        Assert.Empty(await FindDue(fixture));
        Assert.Equal((byte)1, Assert.Single(await Snapshot(fixture)).State);

        await Send(fixture, 0x010C);
        fixture.Clock.Advance(TimeSpan.FromDays(3));
        var captured = Assert.Single(await FindDue(fixture));
        await MoveWire.Send(fixture, 0, 9, 0, 10, 1);
        Assert.Equal(uid, ReadUid(fixture, 10));
        Assert.False(await Complete(fixture, captured));
        Assert.Equal(10, Assert.Single(await Snapshot(fixture)).SlotIndex);
        var current = Assert.Single(await FindDue(fixture));
        Assert.True(await Complete(fixture, current));
        AssertFrame(fixture, 0, 0x00FC, [0, 10, 0]);
        Assert.False(await Complete(fixture, current));
        Assert.Empty(await Snapshot(fixture));

        var inventory = await ReadInventory(fixture);
        var equipment = Assert.Single(inventory.Containers.Single(value => value.ContainerType == InventoryContainerType.Main).Items);
        Assert.Equal((byte)1, equipment.Core.SortLockFlag);
        Assert.Equal((byte)0, equipment.Core.EquipmentLockId);
    }

    [Fact]
    public async Task Invalid_coordinates_and_replayed_frames_cannot_change_the_current_equipment()
    {
        using var fixture = new ShopFixture();
        await fixture.SeedCore(9, StackableItemCore.Create(1, 3000, 1234));
        await fixture.Seed(65, 5000, 3);
        await Send(fixture, 0x010B, slot: 65);
        AssertFrame(fixture, 1, 0x010B, [0, 0x13]);
        await Send(fixture, 0x010B, slot: 10);
        AssertFrame(fixture, 1, 0x010B, [0, 0x15]);
        await Send(fixture, 0x010C);
        AssertFrame(fixture, 1, 0x010C, [0, 0x13, 0, 0, 0, 0]);

        var sequence = EffectRequestTransport.FreshSequence(fixture);
        await Send(fixture, 0x010B, sequence: sequence);
        await Send(fixture, 0x010C);
        await Send(fixture, 0x010D, sequence: sequence);
        Assert.Equal((byte)2, Assert.Single(await Snapshot(fixture)).State);
        AssertFrame(fixture, 1, 0x010C, Convert.FromHexString("0100090080F40300"));
    }

    [Fact]
    public async Task Two_queued_unlock_requests_share_one_deadline_and_replaced_items_are_untouched()
    {
        using var fixture = new ShopFixture();
        await fixture.SeedCore(9, StackableItemCore.Create(1, 3000, 1234));
        await Send(fixture, 0x010B);
        var first = Send(fixture, 0x010C);
        var second = Send(fixture, 0x010C);
        await Task.WhenAll(first.AsTask(), second.AsTask());
        var replies = fixture.Sender.Outbound.Frames.Where(frame => TypeOf(frame) == 0x010C).ToArray();
        Assert.Equal(2, replies.Length);
        Assert.All(replies, reply => Assert.Equal(Convert.FromHexString("0100090080F40300"), reply[15..]));

        fixture.Clock.Advance(TimeSpan.FromDays(3));
        var captured = Assert.Single(await FindDue(fixture));
        await fixture.SeedCore(9, StackableItemCore.Create(1, 3000, 1235));
        Assert.NotEqual(captured.Item?.Value, ReadUid(fixture, 9));
        Assert.False(await Complete(fixture, captured));
        Assert.Empty(await FindDue(fixture));
        Assert.Empty(await Snapshot(fixture));
    }

    [Fact]
    public async Task Entry_recovery_removes_expired_locks_before_building_the_snapshot()
    {
        using var fixture = new ShopFixture();
        await fixture.SeedCore(9, StackableItemCore.Create(1, 3000, 1234));
        await fixture.SeedCore(10, StackableItemCore.Create(1, 3000, 1235));
        await Send(fixture, 0x010B);
        await Send(fixture, 0x010C);
        await Send(fixture, 0x010B, slot: 10);
        fixture.Clock.Advance(TimeSpan.FromDays(3));

        var locks = fixture.Services.GetRequiredService<IEquipmentLockDomainService>();
        await TestGameplay.RunAsync(fixture.Services, () => TestUseCase.RunAsync(fixture.Services,
            () => locks.CompleteAtEntryAsync(fixture.Session.CharacterId, default)));
        Assert.Equal(10, Assert.Single(await Snapshot(fixture)).SlotIndex);
        Assert.Empty(await FindDue(fixture));
        Assert.DoesNotContain(fixture.Sender.Outbound.Frames, frame => TypeOf(frame) == 0x00FC);
    }

    [Fact]
    public async Task A_pending_lock_protects_equipment_from_mail_trade_and_disassembly()
    {
        using var fixture = new ShopFixture(services => services.AddSingleton<IMailItemDefinitionSource, FreeMail>());
        await fixture.SeedCore(9, StackableItemCore.Create(1, 3000, 1234));

        var mail = fixture.Services.GetRequiredService<IMailItemRuleService>();
        var trade = fixture.Services.GetRequiredService<IPlayerTradeItemRuleService>();
        var disjoint = fixture.Services.GetRequiredService<IEquipmentDisjointRuleService>();
        var unlocked = await EquipmentSocketTests.Read(fixture, InventoryContainerType.Main, 9);
        Assert.True((await mail.CanSendAsync(unlocked, false, default)).Allowed);
        Assert.True((await trade.CanTradeAsync(unlocked, BusinessInventorySpace.CarriedEquipment,
            fixture.Clock.GetUtcNow(), default)).Allowed);

        await Send(fixture, 0x010B);
        await Send(fixture, 0x010C);
        var pending = await EquipmentSocketTests.Read(fixture, InventoryContainerType.Main, 9);
        Assert.NotNull(pending.EquipmentUnlockAt);
        Assert.Equal(MailItemSendRefusal.InstanceLocked, (await mail.CanSendAsync(pending, false, default)).Refusal);
        Assert.False((await trade.CanTradeAsync(pending, BusinessInventorySpace.CarriedEquipment,
            fixture.Clock.GetUtcNow(), default)).Allowed);
        Assert.Equal(EquipmentDisjointRejection.CannotDisjoint,
            (await disjoint.ResolveAsync(new(pending.ItemId, pending), EquipmentDisjointSettings.System, 0, default)).Rejection);
        Assert.Equal(unlocked.ItemUid, pending.ItemUid);
    }

    private sealed class FreeMail : IMailItemDefinitionSource
    {
        public ValueTask<MailItemDefinition?> GetAsync(int itemId, CancellationToken ct) =>
            ValueTask.FromResult<MailItemDefinition?>(new(MailItemAttachType.Free, "free", null));
    }

    private static ValueTask Send(ShopFixture fixture, ushort type, byte slot = 9, ushort? sequence = null) =>
        EffectRequestTransport.SendRaw(fixture,
            new GameMessageMetadata(1, type, 0, sequence ?? EffectRequestTransport.FreshSequence(fixture)), [0, slot, 0]);

    private static int ReadUid(ShopFixture fixture, int slot) =>
        fixture.Scalar($"SELECT core_uid FROM item_slots WHERE owner_scope='character' AND owner_id=1 AND list_type=0 AND slot_index={slot}");

    private static ValueTask<CharacterInventoryEntryState> ReadInventory(ShopFixture fixture) =>
        fixture.Services.GetRequiredService<ICharacterInventoryEntryDomainService>()
            .ReadCurrentAsync(fixture.Session.AccountId, fixture.Session.CharacterId, default);

    private static async Task<IReadOnlyList<InventoryEquipmentLockState>> Snapshot(ShopFixture fixture) =>
        (await ReadInventory(fixture)).EquipmentLocks;

    private static ValueTask<IReadOnlyList<DueEquipmentUnlock>> FindDue(ShopFixture fixture) =>
        Run(fixture, new FindDueEquipmentUnlocksCommand());

    private static ValueTask<bool> Complete(ShopFixture fixture, DueEquipmentUnlock due) =>
        Run(fixture, new CompleteEquipmentUnlockCommand(due));

    private static ValueTask<T> Run<T>(ShopFixture fixture, ICommand<T> command) where T : notnull =>
        fixture.Services.GetRequiredService<ICommandBus>().SendInternalAsync(command,
            new(GameplayCallSource.Timer, GameplayCallChain.NewRoot(GameplayCallSource.Timer), typeof(T).Name), default);

    private static ushort TypeOf(byte[] frame) => BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1));

    private static void AssertFrame(ShopFixture fixture, byte selector, ushort type, byte[] body)
    {
        var frame = fixture.Sender.Outbound.Frames.Last();
        Assert.Equal(selector, frame[0]);
        Assert.Equal(type, TypeOf(frame));
        Assert.Equal(body, frame[15..]);
    }
}
