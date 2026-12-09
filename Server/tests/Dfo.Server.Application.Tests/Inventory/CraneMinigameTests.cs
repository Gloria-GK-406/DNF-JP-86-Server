using System.Buffers.Binary;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.Tests.Mail;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Mail;
using Dfo.Server.Data.Networking;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Protocol.Game.BuyItem;
using Dfo.Server.Protocol.Game.CranePickup;
using Dfo.Server.Protocol.Game.CraneStart;
using Dfo.Server.Protocol.Game.Mailbox;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.Inventory;

[Trait("Category", "Unit")]
public sealed class CraneMinigameTests
{
    private const int Coin = 2000;
    private const int Prize = 1000;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Buy_start_and_pick_flow_through_registered_protocols(bool wins)
    {
        using var fixture = Fixture(wins, exchangeIndex: 1);
        Move(fixture, 14, 0);
        await fixture.Seed(65, 5000, 4);
        await WholeBuy.Send(fixture, Coin, 2, 60, 79);
        var buy = Assert.Single(fixture.Sender.Messages.OfType<BuyItemResponse>());
        var slot = (ushort)A21InventoryLayout.ToGameSlot(Assert.Single(buy.Receipt!.GrantedSlots).Slot).Index;
        Assert.Equal(0, fixture.Count(5000));
        Assert.Equal(2, fixture.Count(Coin));
        Assert.Equal(100000, fixture.Gold);

        var startSeq = EffectRequestTransport.FreshSequence(fixture);
        var first = await Start(fixture, slot, startSeq);
        var body = CraneStartEncoder.Encode(first);
        Assert.Equal(31, body.Length);
        Assert.Equal(1, body[0]);
        Assert.Equal(slot, BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(1)));
        Assert.Equal(1, BinaryPrimitives.ReadInt32LittleEndian(body.AsSpan(3)));
        var frames = fixture.Sender.Outbound.Frames;
        Assert.Equal(2, frames.Count);
        Assert.Equal(1, frames[0][0]);
        Assert.Equal(0x01E6, BinaryPrimitives.ReadUInt16LittleEndian(frames[0].AsSpan(1)));
        Assert.Equal(body, frames[0][15..]);
        Assert.Equal(0, frames[1][0]);
        var board = first.Round!.Board;
        Assert.Equal(6, board.Select(x => x.Index).Distinct().Count());

        fixture.Sender.Messages.Clear();
        await EffectRequestTransport.SendRaw(fixture, new(1, 0x01E6, 0, startSeq), SlotBytes(slot));
        Assert.Empty(fixture.Sender.Messages);
        Assert.Equal(1, fixture.Count(Coin));
        Assert.Null((await Pick(fixture, board[0].Index, Prize + 1)).Prize);

        var pickup = await Pick(fixture, board[0].Index, Prize);
        var outcome = CranePickupEncoder.Encode(pickup);
        Assert.Equal(wins, pickup.Prize is not null);
        Assert.Equal(wins ? new byte[] { 1, 0xE8, 3, 0, 0, 2, 0 } : [0, 4], outcome);

        Assert.Null((await Pick(fixture, board[0].Index, Prize)).Prize);
        var mailbox = TestUseCase.Mailbox(fixture.Services);
        var received = await mailbox.InboxAsync(fixture.Session.CharacterId, default);
        if (wins)
        {
            var attachment = Assert.Single(Assert.Single(received).Attachments);
            Assert.Equal(new MailAsset.Stackable(Prize, 2), attachment.Asset);
            Assert.Equal(0, fixture.Count(Prize));
            var previous = fixture.Session;
            TestGameplay.Run(fixture.Services, () => fixture.Services.GetRequiredService<ICharacterContainerDomainService>()
                .Clear(previous.CharacterId));
            fixture.Select(1);
            Assert.NotEqual(previous, fixture.Session);
            fixture.Sender.Messages.Clear();
            await MailboxTestWire.Dispatch(fixture, new MailboxClaimRequest(GameMessageMetadata.Empty,
                checked(0x40000000u + (uint)attachment.Id)));
            Assert.Equal(2, fixture.Count(Prize));
            Assert.Equal(1, fixture.Scalar($"SELECT claimed_flag FROM mailbox_attachments WHERE attachment_id={attachment.Id}"));
        }
        else
            Assert.Empty(received);
    }

    [Fact]
    public async Task A_fresh_start_after_a_local_miss_replaces_the_paid_round_without_accepting_its_pickup()
    {
        using var fixture = Fixture(wins: true, exchangeIndex: 0);
        Move(fixture, 14, 0);
        await fixture.Seed(66, Coin, 3);
        var first = Assert.IsType<CraneStartResult>((await Start(fixture, 66)).Round);

        // In the A21 repro the second start arrived 9.5 seconds after the first ACK, without a pickup.
        fixture.Clock.Advance(TimeSpan.FromSeconds(9.5));
        var second = Assert.IsType<CraneStartResult>((await Start(fixture, 66)).Round);
        Assert.Equal(1, fixture.Count(Coin));
        Assert.All(first.Board, prize => Assert.Null(second.Board.SingleOrDefault(p => p.Index == prize.Index)));
        await SendPickup(fixture, first.Board[0].Index, Prize);
        Assert.Empty(fixture.Sender.Messages);
        Assert.NotNull((await Pick(fixture, second.Board[0].Index, Prize)).Prize);

        // Completing the second round must not make a late pickup from the abandoned first round valid.
        var third = Assert.IsType<CraneStartResult>((await Start(fixture, 66)).Round);
        Assert.Equal(0, fixture.Count(Coin));
        Assert.All(first.Board, prize => Assert.Null(third.Board.SingleOrDefault(p => p.Index == prize.Index)));
        await SendPickup(fixture, first.Board[1].Index, Prize);
        Assert.Empty(fixture.Sender.Messages);
        Assert.Null((await Start(fixture, 66)).Round);
        Assert.NotNull((await Pick(fixture, third.Board[0].Index, Prize)).Prize);
        Assert.Equal(2, fixture.Scalar("SELECT COUNT(*) FROM mailbox_messages"));
    }

    [Fact]
    public async Task Rolling_back_a_pickup_leaves_the_paid_round_and_no_mail()
    {
        using var fixture = Fixture(wins: true, exchangeIndex: 0);
        Move(fixture, 14, 0);
        await fixture.Seed(66, Coin, 1);
        var board = (await Start(fixture, 66)).Round!.Board;
        var crane = fixture.Services.GetRequiredService<ICraneMinigameDomainService>();
        var scope = fixture.Services.GetRequiredService<DomainTransactionScope>();
        await TestGameplay.RunAsync(fixture.Services, async () =>
        {
            await using var rollback = scope.Begin();
            Assert.NotNull((await crane.PickupAsync(fixture.Session, board[0].Index, Prize, default)).Prize);
        });
        Assert.Equal(0, fixture.Scalar("SELECT COUNT(*) FROM mailbox_messages"));
        Assert.Equal(0, fixture.Count(Coin));

        Assert.NotNull((await Pick(fixture, board[0].Index, Prize)).Prize);
        Assert.Null((await Pick(fixture, board[0].Index, Prize)).Prize);
        Assert.Equal(1, fixture.Scalar("SELECT COUNT(*) FROM mailbox_messages"));
    }

    [Fact]
    public async Task Start_checks_area_level_and_slot_then_round_dies_on_move_or_timeout()
    {
        using var fixture = Fixture(wins: true, exchangeIndex: 0);
        await fixture.Seed(66, Coin, 3);
        Assert.Null((await Start(fixture, 66)).Round);
        Move(fixture, 14, 0);
        SetLevel(fixture, 78);
        Assert.Null((await Start(fixture, 66)).Round);
        SetLevel(fixture, 79);
        Assert.Null((await Start(fixture, 65)).Round);
        Assert.Equal(3, fixture.Count(Coin));

        var first = (await Start(fixture, 66)).Round!;
        Move(fixture, 14, 1);
        Move(fixture, 14, 0);
        Assert.Null((await Pick(fixture, first.Board[0].Index, Prize)).Prize);
        var second = (await Start(fixture, 66)).Round!;
        fixture.Clock.Advance(TimeSpan.FromSeconds(31));
        Assert.Null((await Pick(fixture, second.Board[0].Index, Prize)).Prize);
        Assert.Equal(1, fixture.Count(Coin));
        Assert.NotNull((await Start(fixture, 66)).Round);
        Assert.Equal(0, fixture.Count(Coin));
    }

    [SkippableFact]
    public async Task Current_PVF_prices_a_coin_and_produces_a_playable_board()
    {
        Skip.If(new PvfContentOptions().ResolveArchivePath() is null, "PVF_ARCHIVE_PATH is unavailable.");
        using var fixture = new ShopFixture(services =>
        {
            services.AddSingleton(new CraneMinigameOptions(true, 0));
            services.AddSingleton<INpcShopDefinitionSource, PvfNpcShopDefinitionSource>();
            services.AddSingleton<IItemPlacementDefinitionSource, PvfItemPlacementDefinitionSource>();
        });
        SetLevel(fixture, 79);
        Move(fixture, 14, 0);
        var declaration = fixture.Services.GetRequiredService<ICraneMinigameDefinitionSource>().Read();
        Assert.Contains(declaration.Prizes, prize => prize.ItemId == 10000066);
        var cost = fixture.Services.GetRequiredService<ICraneExchangeRuleService>().Exchange()!;
        var placement = await fixture.Services.GetRequiredService<IItemPlacementRuleService>().PlacementForAsync(cost.Cost.ItemId, default);
        var costSlot = A21InventoryLayout.ToGameSlot(new BusinessSlot(placement!.Destination.Space, placement.Destination.FirstIndex)).Index;
        await fixture.Seed(costSlot, cost.Cost.ItemId, cost.Cost.Count, placement.ItemKind);
        await WholeBuy.Send(fixture, cost.CoinId, 1, 60, 79);
        var buy = Assert.Single(fixture.Sender.Messages.OfType<BuyItemResponse>());
        var slot = (ushort)A21InventoryLayout.ToGameSlot(Assert.Single(buy.Receipt!.GrantedSlots).Slot).Index;
        Assert.Equal(1, fixture.Count(cost.CoinId));
        Assert.Equal(0, fixture.Count(cost.Cost.ItemId));

        var start = await Start(fixture, slot);
        Assert.Equal(6, start.Round!.Board.Count);
        Assert.Equal(0, fixture.Count(cost.CoinId));
        var selected = start.Round.Board[0];
        var pickup = await Pick(fixture, selected.Index, (uint)selected.ItemId);
        var inbox = await TestUseCase.Mailbox(fixture.Services).InboxAsync(fixture.Session.CharacterId, default);
        Assert.Equal(pickup.Prize is not null ? 1 : 0, inbox.Count);
        Assert.Null((await Pick(fixture, selected.Index, (uint)selected.ItemId)).Prize);

        const int fragments = 10000066;
        const int ring = 100320079;
        var fragmentPlacement = await fixture.Services.GetRequiredService<IItemPlacementRuleService>().PlacementForAsync(fragments, default);
        var fragmentSlot = A21InventoryLayout.ToGameSlot(new BusinessSlot(fragmentPlacement!.Destination.Space,
            fragmentPlacement.Destination.FirstIndex)).Index;
        await fixture.Seed(fragmentSlot, fragments, 29, fragmentPlacement.ItemKind);
        Assert.Equal(NpcShopRejection.InsufficientMaterials, (await WholeBuy.Command(fixture, ring, 0, 60, 79)).Rejection);
        await fixture.Seed(fragmentSlot, fragments, 30, fragmentPlacement.ItemKind);
        Assert.Equal(NpcShopRejection.None, (await WholeBuy.Command(fixture, ring, 0, 60, 79)).Rejection);
        Assert.Equal(0, fixture.Count(fragments));
        Assert.Equal(1, fixture.Count(ring));
    }

    private static void Move(ShopFixture fixture, byte town, byte area) =>
        TestGameplay.Run(fixture.Services, () => fixture.Services.GetRequiredService<ITownTransitDomainService>()
            .Cross(fixture.Session, new(1, town, area), 0, 0, true));

    private static void SetLevel(ShopFixture fixture, byte level)
    {
        var scale = fixture.Services.GetRequiredService<IExperienceRuleService>().CharacterScale();
        fixture.Sql($"UPDATE characters SET level={level}, exp={scale.ExperienceForLevel(level)} WHERE character_id=1");
    }

    private static ShopFixture Fixture(bool wins, byte exchangeIndex)
    {
        var fixture = new ShopFixture(services =>
        {
            services.AddSingleton(new CraneMinigameOptions(true, exchangeIndex));
            services.AddSingleton<ICraneMinigameDefinitionSource>(new FixedPool(wins));
        });
        SetLevel(fixture, 79);
        fixture.Content.Shops[79] = new(79, 60, [new(null, [Coin])]);
        return fixture;
    }

    private static byte[] SlotBytes(ushort slot)
    {
        var body = new byte[2];
        BinaryPrimitives.WriteUInt16LittleEndian(body, slot);
        return body;
    }

    private static async Task<CraneStartResponse> Start(ShopFixture fixture, ushort slot, ushort? sequence = null)
    {
        fixture.Sender.Messages.Clear();
        await EffectRequestTransport.SendRaw(fixture, new(1, 0x01E6, 0, sequence ?? EffectRequestTransport.FreshSequence(fixture)), SlotBytes(slot));
        return Assert.Single(fixture.Sender.Messages.OfType<CraneStartResponse>());
    }

    private static async Task<CranePickupResponse> Pick(ShopFixture fixture, ushort index, uint item)
    {
        await SendPickup(fixture, index, item);
        return Assert.Single(fixture.Sender.Messages.OfType<CranePickupResponse>());
    }

    private static async Task SendPickup(ShopFixture fixture, ushort index, uint item)
    {
        var body = new byte[6];
        BinaryPrimitives.WriteUInt16LittleEndian(body, index);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(2), item);
        fixture.Sender.Messages.Clear();
        await EffectRequestTransport.SendRaw(fixture, new(1, 0x01E7, 0, EffectRequestTransport.FreshSequence(fixture)), body);
    }

    private sealed class FixedPool(bool wins) : ICraneMinigameDefinitionSource
    {
        public CraneDefinition Read() => new(Coin, 1, [new(1000, 1), new(5000, 2)],
            Enumerable.Range(0, 18).Select(index => new CranePrize((ushort)index, Prize, 2, 1, wins ? 100 : 0)).ToArray());
    }
}
