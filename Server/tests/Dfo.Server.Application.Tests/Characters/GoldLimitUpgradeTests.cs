using System.Buffers.Binary;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Auction;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.Tests.Inventory;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.Characters;

public sealed class GoldLimitUpgradeTests
{
    [Fact]
    public async Task TargetTierUpdatesBothLimitsAndChargesOnceEvenWhenSubmittedTwice()
    {
        using var fixture = new ShopFixture();
        fixture.SetLevel(60);
        fixture.Sql("UPDATE character_stats SET carried_gold=10000000 WHERE character_id=1");

        await Task.WhenAll(
            SendAsync(fixture, 1, 1).AsTask(),
            SendAsync(fixture, 1, 2).AsTask());

        Assert.Equal(5_000_000, fixture.Gold);
        Assert.Equal(500_000_000, Limit(fixture, "gold_carry_limit"));
        Assert.Equal(500_000_000, Limit(fixture, "auction_gold_limit"));
        Assert.Equal(0, Limit(fixture, "gold_carry_limit", 2));
        Assert.Equal(0, Limit(fixture, "auction_gold_limit", 2));

        var frames = fixture.Sender.Outbound.Frames;
        Assert.Single(frames, frame => Is(frame, 1, 0x03BA) && frame.AsSpan(15).SequenceEqual(new byte[] { 1, 1, 0, 0, 0, 0 }));
        Assert.Single(frames, frame => Is(frame, 1, 0x03BA) && frame.AsSpan(15).SequenceEqual(new byte[] { 0, 0, 0, 2, 0, 0, 0 }));
        var state = Assert.Single(frames, frame => Is(frame, 0, 0x039B));
        Assert.Equal(new byte[] { 1 }, state[15..]);
        Assert.Single(frames, frame => Is(frame, 0, 0x000E));
    }

    [Theory]
    [InlineData(59, 5_000_000, 1, 15, 2)]
    [InlineData(60, 4_999_999, 1, 15, 1)]
    [InlineData(60, 5_000_000, 0, 15, 2)]
    [InlineData(60, 5_000_000, 2, 15, 2)]
    [InlineData(60, 5_000_000, 1, 14, 2)]
    [InlineData(60, 5_000_000, 1, 16, 2)]
    public async Task RejectedRequestsPreserveBothLimitsAndGold(byte level, int gold, byte tier, int size, byte reason)
    {
        using var fixture = new ShopFixture();
        fixture.SetLevel(level);
        fixture.Sql($"UPDATE character_stats SET carried_gold={gold} WHERE character_id=1");

        await SendAsync(fixture, tier, 1, size);

        Assert.Equal(gold, fixture.Gold);
        Assert.Equal(0, Limit(fixture, "gold_carry_limit"));
        Assert.Equal(0, Limit(fixture, "auction_gold_limit"));
        var reply = Assert.Single(fixture.Sender.Outbound.Frames);
        Assert.True(Is(reply, 1, 0x03BA));
        Assert.Equal(new byte[] { 0, 0, 0, reason, 0, 0, 0 }, reply[15..]);
    }

    [Fact]
    public async Task ProgressesToMaximumAndUsesTheNewCarryLimit()
    {
        using var fixture = new ShopFixture();
        fixture.SetLevel(60);
        fixture.Sql("UPDATE character_stats SET carried_gold=25000000 WHERE character_id=1");

        for (byte tier = 1; tier <= 4; tier++)
        {
            await SendAsync(fixture, tier, tier);
            Assert.Equal(25_000_000 - tier * 5_000_000, fixture.Gold);
            Assert.Equal(400_000_000 + tier * 100_000_000, Limit(fixture, "gold_carry_limit"));
            Assert.Equal(400_000_000 + tier * 100_000_000, Limit(fixture, "auction_gold_limit"));
        }
        await SendAsync(fixture, 5, 5);
        await SendAsync(fixture, 4, 6);

        Assert.Equal(5_000_000, fixture.Gold);
        Assert.Equal(800_000_000, Limit(fixture, "gold_carry_limit"));
        Assert.Equal(800_000_000, Limit(fixture, "auction_gold_limit"));
        Assert.Equal(4, fixture.Sender.Outbound.Frames.Count(frame => Is(frame, 0, 0x039B)));

        var character = fixture.Services.GetRequiredService<ICharacterDomainService>().Get(fixture.Session.CharacterId);
        Assert.Equal(800_000_000,
            fixture.InTransaction(() => character.AddGoldAsync(800_000_000, default).AsTask().GetAwaiter().GetResult()));
        Assert.Equal(800_000_000, fixture.Gold);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedLimitWriteOrCommitRollsBackTheChargeAndAllowsRetry(bool failAtCommit)
    {
        using var fixture = new ShopFixture();
        fixture.SetLevel(60);
        fixture.Sql("UPDATE character_stats SET carried_gold=5000000 WHERE character_id=1");
        fixture.Sql(failAtCommit ? """
            CREATE TABLE upgrade_parent(id INTEGER PRIMARY KEY);
            CREATE TABLE upgrade_child(id INTEGER REFERENCES upgrade_parent(id) DEFERRABLE INITIALLY DEFERRED);
            CREATE TRIGGER fail_upgrade AFTER UPDATE OF gold_carry_limit ON character_stats
            BEGIN INSERT INTO upgrade_child VALUES(1); END;
            """ : """
            CREATE TRIGGER fail_upgrade BEFORE UPDATE OF gold_carry_limit ON character_stats
            BEGIN SELECT RAISE(ABORT, 'limit write failed'); END;
            """);

        await SendAsync(fixture, 1, 1);

        Assert.Equal(5_000_000, fixture.Gold);
        Assert.Equal(0, Limit(fixture, "gold_carry_limit"));
        Assert.Equal(0, Limit(fixture, "auction_gold_limit"));
        Assert.Equal(new byte[] { 0, 0, 0, 2, 0, 0, 0 }, Assert.Single(fixture.Sender.Outbound.Frames)[15..]);

        fixture.Sql("DROP TRIGGER fail_upgrade");
        await SendAsync(fixture, 1, 2);
        Assert.Equal(0, fixture.Gold);
        Assert.Equal(500_000_000, Limit(fixture, "gold_carry_limit"));
        Assert.Equal(500_000_000, Limit(fixture, "auction_gold_limit"));
    }

    [Fact]
    public async Task UpgradeDoesNotLowerAnExistingAsymmetricLimit()
    {
        using var fixture = new ShopFixture();
        fixture.SetLevel(60);
        fixture.Sql("UPDATE character_stats SET carried_gold=5000000, gold_carry_limit=700000000 WHERE character_id=1");

        await SendAsync(fixture, 1, 1);

        Assert.Equal(0, fixture.Gold);
        Assert.Equal(700_000_000, Limit(fixture, "gold_carry_limit"));
        Assert.Equal(500_000_000, Limit(fixture, "auction_gold_limit"));
        Assert.Equal(new byte[] { 1 }, Assert.Single(fixture.Sender.Outbound.Frames, f => Is(f, 0, 0x039B))[15..]);
    }

    [Fact]
    public async Task AuctionRegistrationReadsTheSellerTierBeforeTakingTheLotOrDeposit()
    {
        using var fixture = new ShopFixture(services =>
        {
            services.AddSingleton<IAuctionItemDefinitionSource, AuctionItems>();
            services.AddSingleton<IMailItemRuleService, AuctionTransfers>();
        });
        fixture.SetLevel(60);
        fixture.Sql("UPDATE character_stats SET carried_gold=6000000 WHERE character_id=1");
        await fixture.Seed(65, 2000, 1);

        await ListAsync(400_000_001, 1);
        Assert.Equal(new byte[] { 0, 0x98, 0 }, Assert.Single(fixture.Sender.Outbound.Frames, f => Is(f, 1, 0x00B7))[15..]);
        Assert.Equal(6_000_000, fixture.Gold);
        Assert.Equal(1, fixture.Count(2000));

        await SendAsync(fixture, 1, 2);
        await ListAsync(500_000_001, 3);
        Assert.Equal(new byte[] { 0, 0x98, 0 }, fixture.Sender.Outbound.Frames.Last(f => Is(f, 1, 0x00B7))[15..]);
        Assert.Equal(1_000_000, fixture.Gold);
        Assert.Equal(1, fixture.Count(2000));

        await ListAsync(500_000_000, 4);
        Assert.Equal(new byte[] { 1, 0 }, fixture.Sender.Outbound.Frames.Last(f => Is(f, 1, 0x00B7))[15..]);
        Assert.Equal(990_000, fixture.Gold);
        Assert.Equal(0, fixture.Count(2000));

        ValueTask ListAsync(int price, ushort sequence)
        {
            var body = new byte[37];
            BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(2), 65);
            BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(4), 2000);
            BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(8), 1);
            BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(12), -1);
            BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(16), price);
            BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(24), 24);
            return EffectRequestTransport.SendRaw(fixture, new GameMessageMetadata(1, 0x00B7, 0, sequence), body);
        }
    }

    private sealed class AuctionItems : IAuctionItemDefinitionSource
    {
        public ValueTask<AuctionItemDefinition?> GetAsync(int itemId, CancellationToken ct) =>
            ValueTask.FromResult<AuctionItemDefinition?>(new(true, 0, false, 2, 50, AuctionItemFamily.Stackable));
    }

    private sealed class AuctionTransfers : IMailItemRuleService
    {
        public ValueTask<MailItemSendDecision> CanSendAsync(ItemSnapshot item, bool sameAccount, CancellationToken ct) =>
            ValueTask.FromResult(new MailItemSendDecision(MailItemSendRefusal.None));
    }

    private static ValueTask SendAsync(ShopFixture fixture, byte target, ushort sequence, int size = 15)
    {
        var body = new byte[size];
        if (size == 15) body[14] = target;
        return EffectRequestTransport.SendRaw(fixture, new GameMessageMetadata(1, 0x03BA, 0, sequence), body);
    }

    private static int Limit(ShopFixture fixture, string column, int characterId = 1) =>
        fixture.Scalar($"SELECT {column} FROM character_stats WHERE character_id={characterId}");

    private static bool Is(byte[] frame, byte family, ushort type) =>
        frame[0] == family && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == type;
}
