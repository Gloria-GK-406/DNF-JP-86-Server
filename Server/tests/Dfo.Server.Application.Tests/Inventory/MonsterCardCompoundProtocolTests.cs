using System.Buffers.Binary;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.Inventory;

public sealed class MonsterCardCompoundProtocolTests
{
    private const ushort Compound = 0x019E;
    private const int Rusty = 2600479;
    private const int Reliable = 2600480;
    private const int CommonA = 3619;
    private const int CommonB = 3620;
    private const int UncommonA = 3610;
    private const int UncommonB = 3611;

    [SkippableTheory]
    [InlineData(Rusty, CommonA, CommonB, false, CommonA)]
    [InlineData(Reliable, UncommonA, UncommonB, true, 3604)]
    public async Task Current_PVF_combination_consumes_three_assets_and_grants_one_card(
        int binder, int first, int second, bool promote, int expectedOutput)
    {
        using var fixture = CreateFixture(promote);
        var binderSlot = await Seed(fixture, binder);
        var firstSlot = await Seed(fixture, first);
        var secondSlot = await Seed(fixture, second, offset: 1);

        await Send(fixture, EffectRequestTransport.FreshSequence(fixture), Body(binderSlot, firstSlot, secondSlot));

        var ack = Ack(fixture);
        Assert.Equal(19, ack.Length);
        Assert.Equal(1, ack[0]);
        Assert.Equal(binderSlot, BinaryPrimitives.ReadUInt16LittleEndian(ack.AsSpan(1)));
        Assert.Equal(firstSlot, BinaryPrimitives.ReadUInt16LittleEndian(ack.AsSpan(3)));
        Assert.Equal(secondSlot, BinaryPrimitives.ReadUInt16LittleEndian(ack.AsSpan(5)));
        Assert.Equal(1, ack[7]);
        Assert.Equal(1, BinaryPrimitives.ReadInt32LittleEndian(ack.AsSpan(14)));
        Assert.Equal(0, ack[18]);
        var outputSlot = BinaryPrimitives.ReadUInt16LittleEndian(ack.AsSpan(8));
        var outputId = BinaryPrimitives.ReadInt32LittleEndian(ack.AsSpan(10));
        Assert.Equal(expectedOutput, outputId);
        Assert.Equal(1, fixture.Count(outputId));
        Assert.Equal(outputId == first ? 1 : 0, fixture.Count(first));
        Assert.Equal(outputId == second ? 1 : 0, fixture.Count(second));
        Assert.Equal(0, fixture.Count(binder));
        Assert.Equal(100000, fixture.Gold);

        var entry = await TestGameplay.RunAsync(fixture.Services, () => fixture.Services
            .GetRequiredService<ICharacterInventoryEntryDomainService>()
            .ReadCurrentAsync(fixture.Session.AccountId, fixture.Session.CharacterId, default).AsTask());
        var main = entry.Containers.Single(container => container.ContainerType == InventoryContainerType.Main);
        Assert.Contains(main.Items, item => item.SlotIndex == outputSlot && item.Core.ItemId == outputId && item.Core.Value == 1);
        Assert.DoesNotContain(main.Items, item => item.SlotIndex == binderSlot
            || item.SlotIndex == secondSlot && item.Core.ItemId == second && second != outputId);
        Assert.Contains(fixture.Sender.Outbound.Frames, frame => frame[0] == 0
            && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == 0x000E);
    }

    [SkippableTheory]
    [InlineData("length")]
    [InlineData("slot")]
    [InlineData("material")]
    [InlineData("mixed")]
    [InlineData("same-insufficient")]
    [InlineData("level")]
    [InlineData("event-binder")]
    public async Task Refusal_preserves_all_assets(string reason)
    {
        using var fixture = CreateFixture();
        var binder = reason switch { "event-binder" => 10006169, "level" => Reliable, _ => Rusty };
        var second = reason switch { "material" => 3215, "mixed" => UncommonA, _ => CommonB };
        var binderSlot = await Seed(fixture, binder);
        var firstSlot = await Seed(fixture, CommonA);
        var otherSlot = await Seed(fixture, second, offset: 1);
        if (reason == "level") fixture.SetLevel(1, character: 1);
        var body = reason switch
        {
            "length" => Body(binderSlot, firstSlot, otherSlot)[..5],
            "slot" => Body(ushort.MaxValue, firstSlot, otherSlot),
            "same-insufficient" => Body(binderSlot, firstSlot, firstSlot),
            _ => Body(binderSlot, firstSlot, otherSlot),
        };

        await Send(fixture, EffectRequestTransport.FreshSequence(fixture), body);

        Assert.Equal(new byte[] { 0, reason == "mixed" ? (byte)0x11 : (byte)0x13 }, Ack(fixture));
        Assert.Single(fixture.Sender.Outbound.Frames);
        Assert.Equal(1, fixture.Count(binder));
        Assert.Equal(1, fixture.Count(CommonA));
        Assert.Equal(1, fixture.Count(second));
        Assert.Equal(100000, fixture.Gold);
    }

    [SkippableTheory]
    [InlineData(3, false, false)]
    [InlineData(2, false, true)]
    [InlineData(3, true, true)]
    public async Task Full_card_tab_uses_post_consumption_capacity_and_existing_stack(int count, bool hasOutputStack, bool succeeds)
    {
        using var fixture = CreateFixture(poolRoll: 500);
        var placement = await fixture.Services.GetRequiredService<IItemPlacementRuleService>().PlacementForAsync(CommonA, default);
        Assert.NotNull(placement);
        var capacity = await fixture.Services.GetRequiredService<IInventoryCapacityDomainService>().OpenSlotCountAsync(
            ContainerId.ForCharacter(fixture.Session.CharacterId, InventoryContainerType.Main), placement.Destination.Space, default);
        var binder = await Seed(fixture, Rusty);
        var materials = await Seed(fixture, CommonA, count);
        for (var offset = 1; offset < capacity; offset++)
            await Seed(fixture, hasOutputStack && offset == 1 ? CommonB : CommonA, offset: offset);
        var initialCount = fixture.Count(CommonA);

        await Send(fixture, EffectRequestTransport.FreshSequence(fixture), Body(binder, materials, materials));

        var ack = Ack(fixture);
        Assert.Equal(succeeds ? 1 : 0, ack[0]);
        Assert.Equal(succeeds ? initialCount - 2 : initialCount, fixture.Count(CommonA));
        Assert.Equal(succeeds ? 0 : 1, fixture.Count(Rusty));
        Assert.Equal(succeeds ? hasOutputStack ? 2 : 1 : 0, fixture.Count(CommonB));
        if (succeeds)
        {
            Assert.Equal(hasOutputStack ? materials + 1 : materials, BinaryPrimitives.ReadUInt16LittleEndian(ack.AsSpan(8)));
            Assert.Equal(CommonB, BinaryPrimitives.ReadInt32LittleEndian(ack.AsSpan(10)));
        }
        else Assert.Equal(new byte[] { 0, 0x04 }, ack);
    }

    [SkippableTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Confirmed_SQL_rollback_preserves_assets_and_the_same_frame_can_retry(bool failsAtCommit)
    {
        var probe = new SqliteTransactionProbe();
        using var fixture = CreateFixture(poolRoll: 500, configure: probe.Configure);
        var binder = await Seed(fixture, Rusty);
        var first = await Seed(fixture, CommonA, 2);
        var sequence = EffectRequestTransport.FreshSequence(fixture);
        var body = Body(binder, first, first);
        fixture.Sql(failsAtCommit
            ? """
              CREATE TABLE card_parent(id INTEGER PRIMARY KEY);
              CREATE TABLE card_child(id INTEGER REFERENCES card_parent(id) DEFERRABLE INITIALLY DEFERRED);
              CREATE TRIGGER card_fault AFTER INSERT ON item_slots BEGIN INSERT INTO card_child VALUES(404); END;
              """
            : "CREATE TRIGGER card_fault BEFORE INSERT ON item_slots BEGIN SELECT RAISE(ABORT,'card compound SQL failure'); END;");

        await Send(fixture, sequence, body);

        Assert.Equal(new byte[] { 0, 0x13 }, Ack(fixture));
        Assert.Single(fixture.Sender.Outbound.Frames);
        Assert.Equal(1, fixture.Count(Rusty));
        Assert.Equal(2, fixture.Count(CommonA));
        Assert.Equal(0, fixture.Count(CommonB));
        var attempt = Assert.Single(probe.Transactions);
        Assert.Equal(DomainTransactionCompletion.ConfirmedRollback, attempt.Completion);
        if (failsAtCommit) SqliteFailureAssertions.FromCommit(attempt, attempt.CommitFailure!.Cause);
        else Assert.Null(attempt.CommitFailure);

        fixture.Sql("DROP TRIGGER card_fault;");
        await Send(fixture, sequence, body);

        Assert.Equal(1, Ack(fixture)[0]);
        Assert.Equal(0, fixture.Count(Rusty));
        Assert.Equal(0, fixture.Count(CommonA));
        Assert.Equal(1, fixture.Count(CommonB));
    }

    [SkippableFact]
    public async Task Committed_same_frame_replays_current_inventory_without_a_second_success()
    {
        using var fixture = CreateFixture(poolRoll: 500);
        var binder = await Seed(fixture, Rusty, 2);
        var first = await Seed(fixture, CommonA, 4);
        var sequence = EffectRequestTransport.FreshSequence(fixture);
        var body = Body(binder, first, first);
        await Send(fixture, sequence, body);
        Assert.Equal(1, Ack(fixture)[0]);
        await Seed(fixture, CommonA, 3);

        await Send(fixture, sequence, body);

        Assert.Single(fixture.Sender.Outbound.Frames, IsAck);
        Assert.True(EffectRequestTransport.IsStateReplay(fixture.Sender.Batches.Last()));
        Assert.Equal(3, EffectRequestTransport.MainValue(fixture, (short)first));
        Assert.Equal(1, fixture.Count(Rusty));
        Assert.Equal(3, fixture.Count(CommonA));
        Assert.Equal(1, fixture.Count(CommonB));
    }

    [SkippableFact]
    public async Task Two_fresh_admissions_for_the_same_assets_settle_only_once()
    {
        using var fixture = CreateFixture(poolRoll: 500);
        var binder = await Seed(fixture, Rusty);
        var first = await Seed(fixture, CommonA, 2);
        var body = Body(binder, first, first);

        var one = Send(fixture, EffectRequestTransport.FreshSequence(fixture), body).AsTask();
        var two = Send(fixture, EffectRequestTransport.FreshSequence(fixture), body).AsTask();
        await Task.WhenAll(one, two);

        var replies = fixture.Sender.Outbound.Frames.Where(IsAck).ToArray();
        Assert.Equal(2, replies.Length);
        Assert.Equal(1, replies[0][15]);
        Assert.Equal(new byte[] { 0, 0x13 }, replies[1][15..]);
        Assert.Equal(0, fixture.Count(Rusty));
        Assert.Equal(0, fixture.Count(CommonA));
        Assert.Equal(1, fixture.Count(CommonB));
    }

    private static ShopFixture CreateFixture(bool promote = false, int poolRoll = 0, Action<IServiceCollection>? configure = null)
    {
        Skip.If(new PvfContentOptions().ResolveArchivePath() is null, "PVF_ARCHIVE_PATH is not available.");
        var fixture = new ShopFixture(services =>
        {
            services.AddSingleton<IItemPlacementDefinitionSource, PvfItemPlacementDefinitionSource>();
            services.AddSingleton<ILotteryRandomSource>(new FixedRolls(promote, poolRoll));
            configure?.Invoke(services);
        });
        fixture.SetLevel(45, character: 1);
        return fixture;
    }

    private static async Task<ushort> Seed(ShopFixture fixture, int itemId, int count = 1, int offset = 0)
    {
        var placement = await fixture.Services.GetRequiredService<IItemPlacementRuleService>().PlacementForAsync(itemId, default);
        Assert.NotNull(placement);
        var slot = A21InventoryLayout.ToGameSlot(new(placement.Destination.Space, placement.Destination.FirstIndex + offset));
        Assert.Equal(InventoryContainerType.Main, slot.Space);
        await fixture.SeedCore(slot.Index, StackableItemCore.Create(placement.ItemKind, itemId, count));
        return checked((ushort)slot.Index);
    }

    private static byte[] Body(ushort binder, ushort first, ushort second)
    {
        var body = new byte[6];
        BinaryPrimitives.WriteUInt16LittleEndian(body, binder);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(2), first);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(4), second);
        return body;
    }

    private static ValueTask Send(ShopFixture fixture, ushort sequence, byte[] body) =>
        EffectRequestTransport.SendRaw(fixture, new(1, Compound, 0, sequence), body);

    private static byte[] Ack(ShopFixture fixture) => fixture.Sender.Outbound.Frames.Last(IsAck)[15..];

    private static bool IsAck(byte[] frame) => frame[0] == 1
        && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == Compound;

    private sealed class FixedRolls(bool promote, int poolRoll) : ILotteryRandomSource
    {
        public long NextInt64(long exclusiveUpperBound) =>
            exclusiveUpperBound == 10_000 ? promote ? 0 : 9_999 : poolRoll;
    }
}
