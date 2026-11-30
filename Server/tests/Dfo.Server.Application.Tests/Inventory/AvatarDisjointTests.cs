using System.Buffers.Binary;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.AvatarDisjoint;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.Inventory;

public sealed class AvatarDisjointTests
{
    [SkippableTheory]
    [InlineData(101550539, 2)]
    [InlineData(101550512, 3)]
    [InlineData(101550535, 3)]
    public async Task Native_request_consumes_avatar_and_delivers_the_configured_emblem_count(int itemId, int count)
    {
        using var shop = AvatarCompoundTests.Fixture();
        await SeedAvatar(shop, itemId);
        var gold = shop.Gold;

        await Send(shop, itemId);

        Assert.Equal(0, shop.Count(itemId));
        Assert.Equal(gold, shop.Gold);
        var body = Assert.Single(shop.Sender.Batches.SelectMany(batch => batch.Frames),
            frame => frame[0] == 1 && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == 0x00CA)[15..];
        Assert.Equal(1, body[0]);
        Assert.Equal(0, BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(1)));
        var rows = BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(3));
        Assert.Equal(5 + rows * 10, body.Length);
        var delivered = 0;
        for (var i = 0; i < rows; i++)
        {
            var row = body.AsSpan(5 + 10 * i);
            Assert.InRange(BinaryPrimitives.ReadUInt16LittleEndian(row), (ushort)289, (ushort)351);
            var reward = BinaryPrimitives.ReadInt32LittleEndian(row[2..]);
            var quantity = BinaryPrimitives.ReadInt32LittleEndian(row[6..]);
            Assert.Equal(quantity, shop.Count(reward));
            delivered += quantity;
        }
        Assert.Equal(count, delivered);
    }

    [SkippableTheory]
    [InlineData("stale")]
    [InlineData("truncated")]
    [InlineData("worn")]
    [InlineData("timed")]
    [InlineData("locked")]
    [InlineData("prohibited")]
    public async Task Invalid_or_restricted_input_keeps_the_avatar(string reason)
    {
        using var shop = Fixture(eligible: reason != "prohibited");
        var container = reason == "worn" ? InventoryContainerType.Equipment : InventoryContainerType.Avatar;
        var expiresAt = reason == "timed" ? (int)shop.Clock.GetUtcNow().AddDays(7).ToUnixTimeSeconds() : 0;
        await shop.SeedCore(0, StackableItemCore.Create(8, OrdinaryAvatar, 12345) with
        {
            EquipmentLockId = reason == "locked" ? (byte)1 : (byte)0,
        }, container, expiresAt);
        var before = shop.StoredCore(0, container);

        if (reason == "truncated")
            await EffectRequestTransport.SendRaw(shop, new GameMessageMetadata(1, 0x00CA, 0, 1), [0, 0]);
        else
            await Send(shop, reason == "stale" ? OrdinaryAvatar + 1 : OrdinaryAvatar);

        Assert.Equal(new byte[] { 0, 0x13 }, Assert.Single(Replies(shop)));
        Assert.Equal(before, shop.StoredCore(0, container));
        Assert.Equal(0, shop.Count(Emblem));
    }

    [SkippableFact]
    public async Task Full_emblem_band_refuses_and_restores_the_source()
    {
        using var shop = Fixture();
        await SeedAvatar(shop, OrdinaryAvatar);
        for (var slot = 289; slot <= 351; slot++)
            await shop.Seed(slot, Emblem, 1000, kind: 9);
        var before = shop.StoredCore(0, InventoryContainerType.Avatar);

        await Send(shop, OrdinaryAvatar);

        Assert.Equal(new byte[] { 0, 4 }, Assert.Single(Replies(shop)));
        Assert.Equal(before, shop.StoredCore(0, InventoryContainerType.Avatar));
        Assert.Equal(63000, shop.Count(Emblem));
        Assert.Equal(0, shop.Scalar("SELECT COUNT(*) FROM mailbox_messages"));
    }

    [SkippableTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Empty_sockets_allow_disjoint_but_an_embedded_emblem_is_preserved(bool embedded)
    {
        using var shop = Fixture();
        await SeedAvatar(shop, OrdinaryAvatar);
        var source = new BusinessSlot(BusinessInventorySpace.Avatar, 0);
        shop.InTransaction(() =>
        {
            var avatars = shop.Services.GetRequiredService<IAvatarDomainService>();
            var avatar = avatars.FindAtAsync(shop.Session.CharacterId, source, default).GetAwaiter().GetResult()!;
            return avatar.EmbedAsync([1], embedded ? [new(0, Emblem)] : [], default).GetAwaiter().GetResult();
        });

        await Send(shop, OrdinaryAvatar);

        Assert.Equal(embedded ? 0 : 1, Assert.Single(Replies(shop))[0]);
        Assert.Equal(embedded ? 1 : 0, shop.Count(OrdinaryAvatar));
        Assert.Equal(embedded ? 0 : 2, shop.Count(Emblem));
    }

    [SkippableFact]
    public async Task Reward_write_failure_rolls_back_and_a_new_request_can_finish()
    {
        using var shop = Fixture();
        await SeedAvatar(shop, OrdinaryAvatar);
        shop.Sql("CREATE TRIGGER refuse_disjoint_reward BEFORE INSERT ON item_slots WHEN NEW.slot_index BETWEEN 289 AND 351 "
            + "BEGIN SELECT RAISE(ABORT,'forced avatar disjoint failure'); END");

        await Send(shop, OrdinaryAvatar);

        Assert.Equal(new byte[] { 0, 0x13 }, Assert.Single(Replies(shop)));
        Assert.Equal(1, shop.Count(OrdinaryAvatar));
        Assert.Equal(0, shop.Count(Emblem));
        shop.Sql("DROP TRIGGER refuse_disjoint_reward");
        await Send(shop, OrdinaryAvatar, sequence: 2);
        Assert.Equal(0, shop.Count(OrdinaryAvatar));
        Assert.Equal(2, shop.Count(Emblem));
    }

    [SkippableFact]
    public async Task Competing_requests_and_replay_do_not_consume_or_pay_twice()
    {
        using var shop = Fixture();
        await SeedAvatar(shop, OrdinaryAvatar);
        await shop.Seed(289, Emblem, 5, kind: 9);

        var first = Send(shop, OrdinaryAvatar).AsTask();
        var second = Send(shop, OrdinaryAvatar, sequence: 2).AsTask();
        await Task.WhenAll(first, second);

        var success = Assert.Single(Replies(shop), body => body[0] == 1);
        Assert.Equal(2, BinaryPrimitives.ReadInt32LittleEndian(success.AsSpan(11)));
        Assert.Equal(0, shop.Count(OrdinaryAvatar));
        Assert.Equal(7, shop.Count(Emblem));

        await SeedAvatar(shop, OrdinaryAvatar);
        shop.Sender.Batches.Clear();
        shop.Sender.Messages.Clear();
        await Send(shop, OrdinaryAvatar);
        Assert.Empty(Replies(shop));
        Assert.Contains(shop.Sender.Batches, EffectRequestTransport.IsStateReplay);
        Assert.Equal(1, shop.Count(OrdinaryAvatar));
        Assert.Equal(7, shop.Count(Emblem));
    }

    [SkippableFact]
    public async Task Reselect_reads_the_committed_avatar_and_emblem_state()
    {
        using var shop = Fixture();
        await SeedAvatar(shop, OrdinaryAvatar);
        await Send(shop, OrdinaryAvatar);
        var owner = shop.Session.CharacterId;
        var containers = shop.Services.GetRequiredService<ICharacterContainerDomainService>();
        var carriedAvatars = containers.GetContainer(owner, InventoryContainerType.Avatar);
        TestGameplay.Run(shop.Services, () => containers.Clear(owner));
        shop.Select(2);
        Assert.Equal(0, shop.Count(Emblem));
        shop.Select(1);
        TestGameplay.Run(shop.Services, () => containers.Register(owner, carriedAvatars));

        var slots = shop.Services.GetRequiredService<IBusinessInventorySlotDomainService>();
        var avatar = slots.Get(shop.Session.CharacterId, new(BusinessInventorySpace.Avatar, 0));
        Assert.Null(await avatar.Container.GetAsync(0, default));
        var emblem = slots.Get(shop.Session.CharacterId, new(BusinessInventorySpace.AvatarEmblem, 0));
        Assert.Equal(2, (await emblem.Container.GetAsync(0, default))?.Count);
    }

    [SkippableFact]
    public async Task Every_pvf_candidate_can_be_delivered_to_the_emblem_band()
    {
        using var shop = AvatarCompoundTests.Fixture();
        var pools = shop.Services.GetRequiredService<IAvatarDisjointDefinitionSource>().RewardPools();
        Assert.NotNull(pools);
        var placements = shop.Services.GetRequiredService<IItemPlacementRuleService>();
        foreach (var pool in new[] { pools.Splendid, pools.Brilliant, pools.Platinum })
        {
            Assert.NotEmpty(pool);
            foreach (var id in pool)
            {
                var placement = await placements.PlacementForAsync(id, default);
                Assert.NotNull(placement);
                Assert.Equal(BusinessInventorySpace.AvatarEmblem, placement.Destination.Space);
                Assert.Equal(ItemWorldClass.Interchangeable, placement.WorldClass);
            }
        }
    }

    private const int OrdinaryAvatar = 101550539;
    private const int Emblem = 2550046;

    private static ShopFixture Fixture(bool eligible = true) => AvatarCompoundTests.Fixture(configure: services =>
        services.AddSingleton<IAvatarDisjointDefinitionSource>(new FixedRewards(eligible)));

    private sealed class FixedRewards(bool eligible) : IAvatarDisjointDefinitionSource
    {
        public ValueTask<AvatarDisjointTemplate?> GetAvatarAsync(int itemId, CancellationToken ct) =>
            ValueTask.FromResult<AvatarDisjointTemplate?>(itemId == OrdinaryAvatar ? new(1, false, !eligible) : null);

        public AvatarDisjointRewardPools RewardPools() => new([Emblem], [], []);
    }

    private static Task SeedAvatar(ShopFixture shop, int itemId, InventoryContainerType container = InventoryContainerType.Avatar,
        int expiresAt = 0) => shop.SeedCore(0, StackableItemCore.Create(8, itemId, 12345), container, expiresAt);

    private static IEnumerable<byte[]> Replies(ShopFixture shop) => shop.Sender.Messages.OfType<AvatarDisjointResponse>()
        .Select(message => Assert.Single(new AvatarDisjointEncoder().Encode(message))[15..]);

    private static ValueTask Send(ShopFixture shop, int itemId, ushort sequence = 1, ushort slot = 0)
    {
        var bytes = new byte[6];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes, slot);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(2), itemId);
        return EffectRequestTransport.SendRaw(shop, new GameMessageMetadata(1, 0x00CA, 0, sequence), bytes);
    }
}
