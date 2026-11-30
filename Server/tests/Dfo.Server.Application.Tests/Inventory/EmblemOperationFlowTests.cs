using System.Buffers.Binary;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.Inventory;

public sealed class EmblemOperationFlowTests
{
    private const ushort CompoundType = 0x0100;
    private const ushort CollectType = 0x03B8;
    private const int Box = 4000;
    private const int First = 5000;
    private const int Second = 5001;
    private const int OtherGrade = 5002;
    private const int Reward = 5003;

    [Fact]
    public async Task Same_stack_compound_reuses_the_slot_and_persists_across_selection()
    {
        using var f = Fixture();
        await f.Seed(289, First, 2, 9);
        var request = Materials((First, 289), (First, 289));
        await SendAsync(f, CompoundType, request);
        Assert.Equal(0, f.Count(First));
        Assert.Equal(1, f.Count(Reward));
        var frames = f.Sender.Batches.Single().Frames;
        Assert.Equal(new byte[] { 1, 1, 0x8B, 0x13, 0, 0, 1, 0, 0, 0 }, frames[0][15..]);
        Assert.Equal(2, frames.Count(frame => Type(frame) == 0x000E));

        await SendAsync(f, CompoundType, request);
        Assert.True(EffectRequestTransport.IsStateReplay(f.Sender.Batches.Last()));
        Assert.Equal(1, f.Sender.Outbound.Frames.Count(frame => Type(frame) == CompoundType));
        Reselect(f);
        Assert.Equal(Reward, (await EquipmentSocketTests.Read(f, InventoryContainerType.Main, 289)).ItemId);
        Assert.Equal(100000, f.Scalar("SELECT carried_gold FROM character_stats WHERE character_id=1"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Duplicate_intent_with_distinct_sequences_competes_for_current_assets(bool compound)
    {
        using var f = Fixture();
        var type = compound ? CompoundType : CollectType;
        var request = compound ? Materials((First, 289), (Second, 290)) : Collection();
        if (compound)
        {
            await f.Seed(289, First, 1, 9);
            await f.Seed(290, Second, 1, 9);
        }
        else
            await SeedCollectionAsync(f);

        await Task.WhenAll(SendAsync(f, type, request).AsTask(), SendAsync(f, type, request, 8).AsTask());
        var outcomes = f.Sender.Outbound.Frames.Where(frame => Type(frame) == type).Select(frame => frame[15..]).ToArray();
        if (compound)
        {
            Assert.Equal(1, f.Count(Reward));
            Assert.Single(outcomes, body => body[0] == 1);
            Assert.Single(outcomes, body => body[0] == 0);
        }
        else
        {
            Assert.Equal(1, f.Count(First));
            Assert.Equal(0, f.Count(Second));
            Assert.Equal(1, f.Count(Box));
            Assert.Single(outcomes, body => BinaryPrimitives.ReadInt32LittleEndian(body.AsSpan(5)) == First);
            Assert.Single(outcomes, body => BinaryPrimitives.ReadUInt32LittleEndian(body.AsSpan(1)) == 4);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Full_emblem_bag_leaves_inputs_and_equipment_unchanged(bool compound)
    {
        using var f = Fixture();
        for (var slot = 289; slot <= 351; slot++)
            await f.Seed(slot, compound ? First : Second, 3, 9);
        if (compound)
        {
            var before = f.Count(First);
            await SendAsync(f, CompoundType, Materials((First, 289), (First, 290)));
            Assert.Equal(before, f.Count(First));
            Assert.Equal(0, f.Count(Reward));
            Assert.Equal(new byte[] { 0, 0x17 }, Assert.Single(f.Sender.Outbound.Frames)[15..]);
        }
        else
        {
            await SeedCollectionAsync(f);
            var before = await EquipmentSocketTests.Read(f, InventoryContainerType.Main, 9);
            await SendAsync(f, CollectType, Collection());
            Assert.Equal(before, await EquipmentSocketTests.Read(f, InventoryContainerType.Main, 9));
            Assert.Equal(2, f.Count(Box));
            Assert.Equal(0, f.Count(First));
            Assert.All(f.Sender.Outbound.Frames, frame => Assert.Equal(CollectType, Type(frame)));
        }
    }

    [Fact]
    public async Task Invalid_compound_count_identity_and_grade_cannot_spend_materials()
    {
        using var f = Fixture();
        await f.Seed(289, First, 1, 9);
        await f.Seed(290, OtherGrade, 1, 9);
        await SendAsync(f, CompoundType, Materials((First, 289)));
        await SendAsync(f, CompoundType, Materials((First, 289), (First, 289)), 8);
        await SendAsync(f, CompoundType, Materials((First, 289), (OtherGrade, 290)), 9);
        await SendAsync(f, CompoundType, Materials((First, 289), (Second, 290)), 10);
        Assert.Equal(1, f.Count(First));
        Assert.Equal(1, f.Count(OtherGrade));
        Assert.Equal(0, f.Count(Reward));
        Assert.Equal(4, f.Sender.Outbound.Frames.Count);
        Assert.All(f.Sender.Outbound.Frames, frame => Assert.Equal(new byte[] { 0, 0x16 }, frame[15..]));
    }

    [Theory]
    [InlineData(10, 1)]
    [InlineData(0, 0)]
    public async Task Rejected_booster_definition_or_draw_cannot_spend_materials(int weight, int purchaseSelectionGroups)
    {
        using var f = Fixture(weight, purchaseSelectionGroups);
        await f.Seed(289, First, 2, 9);
        await SendAsync(f, CompoundType, Materials((First, 289), (First, 289)));

        Assert.Equal(2, f.Count(First));
        Assert.Equal(0, f.Count(Reward));
        Assert.Equal(new byte[] { 0, 0x16 }, Assert.Single(f.Sender.Outbound.Frames)[15..]);
    }

    [Fact]
    public async Task Collection_rollback_removes_grant_then_retry_keeps_uid_and_two_empty_sockets()
    {
        using var f = Fixture();
        await SeedCollectionAsync(f);
        var before = await EquipmentSocketTests.Read(f, InventoryContainerType.Main, 9);
        var request = Collection();
        f.Sql("CREATE TRIGGER collect_fault BEFORE UPDATE ON items BEGIN SELECT RAISE(ABORT,'collect fault'); END");
        await SendAsync(f, CollectType, request);
        Assert.Equal(0, f.Count(First));
        Assert.Equal(2, f.Count(Box));
        Assert.Equal(before, await EquipmentSocketTests.Read(f, InventoryContainerType.Main, 9));
        Assert.All(f.Sender.Outbound.Frames, frame => Assert.Equal(CollectType, Type(frame)));

        f.Sql("DROP TRIGGER collect_fault");
        await SendAsync(f, CollectType, request);
        Assert.Equal(new byte[] { 1, 0, 0, 0, 0, 0x88, 0x13, 0, 0 }, f.Sender.Batches.Last().Frames[0][15..]);
        await SendAsync(f, CollectType, request);
        Assert.True(EffectRequestTransport.IsStateReplay(f.Sender.Batches.Last()));
        Reselect(f);
        Assert.Equal(1, f.Count(First));
        Assert.Equal(0, f.Count(Second));
        Assert.Equal(1, f.Count(Box));
        Assert.Equal(before with { EmblemId1 = -1, EmblemId2 = -1 },
            await EquipmentSocketTests.Read(f, InventoryContainerType.Main, 9));
    }

    [Theory]
    [InlineData(Second, 3001, 1)]
    [InlineData(OtherGrade, 3000, 2)]
    [InlineData(-1, 3000, 4)]
    public async Task Invalid_collection_keeps_all_assets_and_resets_the_window(int second, int targetId, byte status)
    {
        using var f = Fixture();
        await SeedCollectionAsync(f);
        await f.SeedCore(9, EquipmentSocketTests.Equipment(2) with { EmblemId1 = First, EmblemId2 = second });
        var before = await EquipmentSocketTests.Read(f, InventoryContainerType.Main, 9);
        var request = Collection();
        BinaryPrimitives.WriteInt32LittleEndian(request.AsSpan(22), targetId);
        await SendAsync(f, CollectType, request);
        var frames = f.Sender.Batches.Single().Frames;
        Assert.Equal(2, frames.Length);
        Assert.Equal(new byte[] { 1, status, 0, 0, 0, 0, 0, 0, 0 }, frames[0][15..]);
        Assert.Equal(new byte[] { 1, 0, 0, 0, 0, 255, 255, 255, 255 }, frames[1][15..]);
        Assert.Equal(before, await EquipmentSocketTests.Read(f, InventoryContainerType.Main, 9));
        Assert.Equal(2, f.Count(Box));
        Assert.Equal(0, f.Count(First));
    }

    [PvfFact]
    public async Task Current_archive_recipes_and_historical_collection_shape_reach_the_normal_handlers()
    {
        using var f = new ShopFixture(services =>
            services.AddSingleton<IItemPlacementDefinitionSource, PvfItemPlacementDefinitionSource>());
        var emblems = f.Services.GetRequiredService<IEmblemDefinitionSource>();
        var packages = f.Services.GetRequiredService<IPackageOpeningRuleService>();
        var rules = f.Services.GetRequiredService<EmblemOperationRuleService>();
        var placements = f.Services.GetRequiredService<IItemPlacementDefinitionSource>();
        var rewardIds = new HashSet<int>();
        var booster = 10095581;
        for (var grade = 1; grade <= 4; grade++)
            for (var count = 2; count <= (grade == 4 ? 2 : 5); count++)
            {
                Assert.Equal(booster, emblems.FindCompoundBooster(grade, count));
                var package = await packages.DefinitionAsync(booster++, OpeningPackageKind.Package, default);
                var pool = Assert.Single(package.Pools);
                Assert.Equal(1, pool.Draws);
                Assert.All(pool.Choices, choice => Assert.Equal(1, choice.Reward.Count));
                var reward = Assert.IsType<OpeningReward>(await rules.DrawAsync(grade, count, default));
                Assert.Contains(pool.Choices, choice => choice.Weight > 0 && choice.Reward == reward);
                rewardIds.UnionWith(pool.Choices.Where(choice => choice.Weight > 0).Select(choice => choice.Reward.ItemId));
            }
        foreach (var rewardId in rewardIds)
        {
            var placement = await placements.GetAsync(rewardId, default);
            Assert.True(placement?.Destination.Space == BusinessInventorySpace.AvatarEmblem, $"Reward {rewardId} is not an inventory emblem.");
        }
        Assert.Null(await emblems.FindCollectorGradeAsync(2682964, default));
        Assert.Equal(2, await emblems.FindCollectorGradeAsync(2682963, default));
        Assert.Equal(3, await emblems.FindCollectorGradeAsync(2682966, default));

        await f.Seed(289, 2520035, 2, 9);
        await SendAsync(f, CompoundType, Materials((2520035, 289), (2520035, 289)));
        var result = Assert.Single(f.Sender.Outbound.Frames, frame => Type(frame) == CompoundType);
        Assert.Equal(1, result[15]);
        Assert.Equal(1, f.Count(BinaryPrimitives.ReadInt32LittleEndian(result.AsSpan(17))));

        await f.Seed(4, 2682966, 1, 2);
        await f.SeedCore(9, EquipmentSocketTests.Equipment(2) with
        {
            ItemId = 100130444, EmblemId1 = 2520035, EmblemId2 = 2520037,
        });
        var sample = Convert.FromHexString("0400000032000000010000000900040056F0280009008CDEF705");
        await SendAsync(f, CollectType, sample, 8);
        var ack = Assert.Single(f.Sender.Outbound.Frames, frame => Type(frame) == CollectType);
        Assert.Equal(new byte[] { 1, 0, 0, 0, 0, 0xE3, 0x73, 0x26, 0 }, ack[15..]);
        Assert.Equal(0, f.Count(2682966));
        Assert.Equal(1, f.Count(2520035));
        Assert.Equal(-1, (await EquipmentSocketTests.Read(f, InventoryContainerType.Main, 9)).EmblemId2);
    }

    private static ShopFixture Fixture(int weight = 10, int purchaseSelectionGroups = 0) =>
        EquipmentSocketTests.Fixture(configure: services =>
        {
            var content = new Content(weight, purchaseSelectionGroups);
            services.AddSingleton<IEmblemDefinitionSource>(content);
            services.AddSingleton<IPackageOpeningDefinitionSource>(content);
            services.AddSingleton<ICharacterItemUseDomainService, Available>();
        });

    private static void Reselect(ShopFixture f)
    {
        var previous = f.Session.CharacterId;
        TestGameplay.Run(f.Services, () =>
            f.Services.GetRequiredService<ICharacterContainerDomainService>().Clear(previous));
        f.Select(2);
        f.Select(1);
    }

    private static async Task SeedCollectionAsync(ShopFixture f)
    {
        await f.Seed(65, Box, 2);
        await f.SeedCore(9, EquipmentSocketTests.Equipment(2) with { EmblemId1 = First, EmblemId2 = Second });
    }

    private static ValueTask SendAsync(ShopFixture f, ushort type, byte[] body, ushort sequence = 7) =>
        EffectRequestTransport.SendRaw(f, new(1, type, 0, sequence), body);

    private static ushort Type(byte[] frame) => BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1));

    private static byte[] Materials(params (int ItemId, ushort Slot)[] inputs)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write((byte)inputs.Length);
        foreach (var (itemId, slot) in inputs)
        {
            writer.Write(itemId);
            writer.Write(slot);
        }
        return stream.ToArray();
    }

    private static byte[] Collection()
    {
        var body = new byte[26];
        // The request must succeed with arbitrary values in the uninitialized prefix.
        body.AsSpan(0, 14).Fill(0xA5);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(14), 65);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(16), Box);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(20), 9);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(22), 3000);
        return body;
    }

    private sealed class Content(int weight, int purchaseSelectionGroups)
        : IEmblemDefinitionSource, IPackageOpeningDefinitionSource
    {
        public int? FindCompoundBooster(int grade, int count) => grade == 2 && count == 2 ? 1 : null;
        public ValueTask<int?> FindCollectorGradeAsync(int itemId, CancellationToken ct) => ValueTask.FromResult<int?>(itemId == Box ? 2 : null);
        public ValueTask<int?> FindEmblemGradeAsync(int itemId, CancellationToken ct) =>
            ValueTask.FromResult<int?>(itemId switch { First or Second => 2, OtherGrade => 3, _ => null });
        public ValueTask<OpeningPackageDefinition?> GetAsync(int itemId, CancellationToken ct) =>
            ValueTask.FromResult<OpeningPackageDefinition?>(new(itemId, OpeningPackageKind.Package, [],
                [new(1, [new(new(Reward, 1), weight)])], 0, 0, 0, 1, false, [])
            {
                PurchaseSelectionGroups = purchaseSelectionGroups,
            });
        public ValueTask<OpeningRewardItemDefinition?> GetRewardAsync(int itemId, CancellationToken ct) =>
            ValueTask.FromResult<OpeningRewardItemDefinition?>(null);
    }

    private sealed class Available : ICharacterItemUseDomainService
    {
        public ValueTask<ItemUsability> CanUseAsync(CharacterId character, int itemId, CancellationToken ct) =>
            ValueTask.FromResult(ItemUsability.Allowed);
        public ValueTask<ItemUsability> CanUseAtAsync(CharacterId character, int itemId, DateTimeOffset at, CancellationToken ct) =>
            ValueTask.FromResult(ItemUsability.Allowed);
        public ValueTask<ItemUsePlace?> PlaceAsync(CharacterId character, CancellationToken ct) =>
            ValueTask.FromResult<ItemUsePlace?>(ItemUsePlace.Village);
        public ValueTask<ItemUseCandidate?> FactsAsync(CharacterId character, ItemCooldownPolicy? cooldown, DateTimeOffset at,
            CancellationToken ct) => ValueTask.FromResult<ItemUseCandidate?>(null);
    }
}
