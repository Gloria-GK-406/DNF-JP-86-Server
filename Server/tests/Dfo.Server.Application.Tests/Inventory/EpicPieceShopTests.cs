using System.Buffers.Binary;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Networking.Runtime;
using Dfo.Server.Protocol.Game.EpicPieceShop;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.Inventory;

public sealed class EpicPieceShopTests
{
    private const int Target = 10300000;
    private const int Map = 60064;
    private static readonly MazeCell Room = new(0, 0);

    [Fact]
    public async Task The_real_commands_refresh_once_and_only_spend_the_committed_offer_once()
    {
        using var fixture = Fixture();
        var wire = new GameInboundFrameCounter();
        await Send(fixture, wire, 1, 0x032E, Target);
        Assert.False(Reply(fixture).Succeeded);
        Assert.True(Begin(fixture).EpicPieceShopAppeared);
        await Send(fixture, wire, 2, 0x032E, Target);
        Assert.True(Reply(fixture).Succeeded);
        var initial = Offer(fixture);
        Assert.Equal(3, initial.Materials.Count(id => id is > Target and <= Target + 4));
        Assert.Equal(2, initial.Materials.Count(id => id is >= Target + 5 and <= Target + 7));
        Assert.Equal(5, initial.Materials.Distinct().Count());

        await Send(fixture, wire, 3, 0x032E, Target + 1);
        Assert.False(Reply(fixture).Succeeded);
        await Send(fixture, wire, 4, 0x032F);
        Assert.True(Reply(fixture).Succeeded);
        Assert.Equal(0, fixture.Gold);
        var refreshed = Offer(fixture);
        Assert.False(initial.Materials.ToHashSet().SetEquals(refreshed.Materials));
        Assert.Equal(1, refreshed.ListChanges);
        await Send(fixture, wire, 4, 0x032F);
        Assert.Equal(2, fixture.Sender.Messages.OfType<EpicPieceShopMaterials>().Count());
        await Send(fixture, wire, 5, 0x032F);
        Assert.False(Reply(fixture).Succeeded);
        Assert.Same(refreshed, Offer(fixture));

        await Send(fixture, wire, 6, 0x0330);
        Assert.True(Reply(fixture).Succeeded);
        Assert.Equal(5, Balance(fixture, Target));
        Assert.All(Enumerable.Range(Target + 1, 8), id =>
            Assert.Equal(refreshed.Materials.Contains(id) ? 20 : 30, Balance(fixture, id)));
        Assert.Equal(6, Assert.Single(fixture.Sender.Messages.OfType<EpicBookStateMessage>()).Pieces.Count);
        await Send(fixture, wire, 7, 0x0330);
        Assert.False(Reply(fixture).Succeeded);
        Assert.Equal(5, Balance(fixture, Target));
        Assert.All(refreshed.Materials, id => Assert.Equal(20, Balance(fixture, id)));
    }

    [Fact]
    public async Task Rolled_back_work_units_leave_gold_materials_and_the_right_to_retry()
    {
        using var fixture = Fixture();
        Assert.True(Begin(fixture).EpicPieceShopAppeared);
        var wire = new GameInboundFrameCounter();
        await Send(fixture, wire, 1, 0x032E, Target);
        var offer = Offer(fixture);

        // An uncommitted action stages both SQLite and run state but publishes neither.
        await TestGameplay.RunAsync(fixture.Services, async () =>
        {
            var shop = fixture.Services.GetRequiredService<IEpicPieceShopDomainService>();
            await using (var tx = fixture.Services.GetRequiredService<DomainTransactionScope>().Begin())
                Assert.True((await shop.HandleAsync(fixture.Session, EpicPieceShopAction.ChangeMaterials, 0, default)).Succeeded);
            await using (var tx = fixture.Services.GetRequiredService<DomainTransactionScope>().Begin())
                Assert.True((await shop.HandleAsync(fixture.Session, EpicPieceShopAction.Complete, 0, default)).Succeeded);
        });
        Assert.Equal(100_000, fixture.Gold);
        Assert.Equal(0, Balance(fixture, Target));
        Assert.All(offer.Materials, id => Assert.Equal(30, Balance(fixture, id)));

        var missing = offer.Materials[0];
        fixture.Sql($"UPDATE account_epic_pieces SET count=9 WHERE account_id=1 AND piece_id={missing}");
        await Send(fixture, wire, 2, 0x0330);
        Assert.False(Reply(fixture).Succeeded);
        Assert.Equal(0, Balance(fixture, Target));
        Assert.All(offer.Materials, id => Assert.Equal(id == missing ? 9 : 30, Balance(fixture, id)));

        fixture.Sql($"UPDATE account_epic_pieces SET count=10 WHERE account_id=1 AND piece_id={missing}");
        await Send(fixture, wire, 3, 0x0330);
        Assert.True(Reply(fixture).Succeeded);
        Assert.Equal(5, Balance(fixture, Target));
    }

    [Theory]
    [InlineData(0, true, false)]
    [InlineData(100, false, false)]
    [InlineData(100, true, true)]
    public void Appearance_requires_an_enabled_completed_hell_room(int chance, bool hell, bool appears)
    {
        using var fixture = Fixture(chance);
        var change = Begin(fixture, hell);

        Assert.Equal(appears, change.EpicPieceShopAppeared);
        Assert.Equal(appears, change.Run.EpicPieceShopAvailable);
        Assert.Equal(hell ? new DungeonRunModeState.Hell(appears) : null, change.Run.ModeState);
    }

    [Fact]
    public void Appearance_list_and_acknowledgements_use_the_a21_wire_selectors()
    {
        static void CheckHeader(byte[] frame, byte selector, ushort type)
        {
            Assert.Equal(selector, frame[0]);
            Assert.Equal(type, BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)));
        }

        var appearance = Assert.Single(new EpicPieceShopAppearanceEncoder().Encode(new EpicPieceShopAppearance()));
        CheckHeader(appearance, 0, 0x02E8);
        Assert.Equal(new byte[] { 1 }, appearance[15..]);

        var offer = new EpicPieceShopOffer(Target, [Target + 1, Target + 2, Target + 3, Target + 4, Target + 5], 10, 0, 0);
        var list = Assert.Single(new EpicPieceShopMaterialsEncoder().Encode(new EpicPieceShopMaterials(offer)));
        CheckHeader(list, 0, 0x02E9);
        Assert.Equal(56, list.Length);
        Assert.Equal(5, list[15]);
        for (var i = 0; i < offer.Materials.Length; i++)
        {
            Assert.Equal(offer.Materials[i], BinaryPrimitives.ReadInt32LittleEndian(list.AsSpan(16 + 8 * i)));
            Assert.Equal(10, BinaryPrimitives.ReadInt32LittleEndian(list.AsSpan(20 + 8 * i)));
        }

        var replies = new EpicPieceShopReplyEncoder();
        foreach (var (action, type) in new (EpicPieceShopAction, ushort)[]
        {
            (EpicPieceShopAction.SelectTarget, 0x032E), (EpicPieceShopAction.ChangeMaterials, 0x032F),
            (EpicPieceShopAction.Complete, 0x0330),
        })
        {
            var acknowledged = Assert.Single(replies.Encode(new EpicPieceShopReply(action, true)));
            CheckHeader(acknowledged, 1, type);
            Assert.Equal(new byte[] { 1 }, acknowledged[15..]);
        }
    }

    [SkippableFact]
    public async Task Dev_archive_can_quote_the_golden_stone_and_shura_targets()
    {
        Skip.If(new PvfContentOptions().ResolveArchivePath() is null, "PVF_ARCHIVE_PATH is not available.");
        using var fixture = new ShopFixture(useArchive: true);
        var rules = fixture.Services.GetRequiredService<EpicPieceShopRuleService>();
        var terms = Assert.IsType<EpicPieceShopTerms>(rules.Terms);
        Assert.Equal(new EpicPieceShopTerms(5, 10, 3, 2, 5, 100_000), terms);
        foreach (var target in new[] { Target, 10300514 })
        {
            var materials = await rules.DrawAsync(terms, target, [], default);
            Assert.Equal(5, materials.Distinct().Count());
            Assert.DoesNotContain(target, materials);
        }
    }

    private static ShopFixture Fixture(int chance = 100)
    {
        var content = new ShopContent();
        var fixture = new ShopFixture(services =>
        {
            services.AddSingleton(new EpicPieceShopOptions(chance));
            services.AddSingleton<IEpicBookDefinitionSource>(content);
            services.AddSingleton<IEquipmentDefinitionSource>(content);
            services.AddSingleton<IEpicPieceShopContentSource>(content);
        });
        fixture.Sql("INSERT INTO account_epic_pieces(account_id, piece_id, count) VALUES " +
            string.Join(",", Enumerable.Range(Target + 1, 8).Select(id => $"(1,{id},30)")));
        return fixture;
    }

    private static DungeonActorDeathChange Begin(ShopFixture fixture, bool hell = true)
    {
        return TestGameplay.Run(fixture.Services, () =>
        {
            var character = fixture.Session.CharacterId;
            var runs = fixture.Services.DungeonRuns();
            var mode = hell ? (DungeonRunMode)new DungeonRunMode.Hell(new(2, Room, Map, []))
                : new DungeonRunMode.Plain(DungeonRunKind.Ordinary);
            var layout = new DungeonLayout(77, 0, 1, 1, Room, Room, Map, 0,
                new Dictionary<MazeCell, DungeonCellDefinition> { [Room] = DungeonCellDefinition.Fixed(Map) }) { Mode = mode };
            var enemy = new DungeonCellActorState(1, new DungeonRoomActor(20444, 75, 5), true, false, [], false)
            { IsHellTemplate = true, HellGroupIndex = 136, EligibleForHellGroupReward = true };
            var seed = new DungeonCellSeed(Room, Map, 1, [enemy], []) { HellGroups = [new(136, [1], [])] };
            var run = fixture.InTransaction(() => runs.PreparePartyEntry(
                [new(fixture.Session.AccountId, character, 0, true)], layout,
                DungeonDifficulty.Normal, seed, DungeonRunId.New(), fixture.Clock.GetUtcNow())).Run;
            Assert.Null(run.ModeState);
            Assert.NotNull(runs.TryMarkParticipantReady(character, run.RunId, run.RoomVersion));
            var claim = Assert.IsType<DungeonActorDeathClaim>(runs.TryClaimActorDeath(character, 1));
            var change = Assert.IsType<DungeonActorDeathChange>(runs.CommitActorDeathChange(claim));
            Assert.Null(runs.CommitActorDeathChange(claim));
            return change;
        });
    }

    private static ValueTask Send(ShopFixture fixture, GameInboundFrameCounter wire, ushort sequence, ushort type, int? target = null)
    {
        var (ordinal, fresh) = wire.Observe(sequence);
        var body = target is null ? [] : new byte[4];
        if (target is { } piece) BinaryPrimitives.WriteInt32LittleEndian(body, piece);
        var metadata = new GameMessageMetadata(1, type, 0, sequence)
        { InboundOrdinal = ordinal, SequenceIsFresh = fresh }.WithRawBody(body);
        var message = new EpicPieceShopDecoder().Decode(metadata, body);
        return fixture.Services.GetRequiredService<INetworkMessageDispatcher>().DispatchAsync(new(fixture.Connection), message, default);
    }

    private static EpicPieceShopReply Reply(ShopFixture fixture) => fixture.Sender.Messages.OfType<EpicPieceShopReply>().Last();
    private static EpicPieceShopOffer Offer(ShopFixture fixture) => fixture.Sender.Messages.OfType<EpicPieceShopMaterials>().Last().Offer;
    private static int Balance(ShopFixture fixture, int id) => fixture.Scalar(
        $"SELECT COALESCE(SUM(count),0) FROM account_epic_pieces WHERE account_id=1 AND piece_id={id}");

    private sealed class ShopContent : IEpicBookDefinitionSource, IEquipmentDefinitionSource, IEpicPieceShopContentSource
    {
        public IReadOnlyList<EpicPieceDefinition> Load() => Enumerable.Range(Target, 9).Select(id => new EpicPieceDefinition(id, id + 100)).ToArray();
        public ValueTask<int> InitializeAsync(CancellationToken cancellationToken) => ValueTask.FromResult(9);
        public ValueTask<EquipmentDefinition?> GetEquipmentAsync(int itemId, CancellationToken cancellationToken) =>
            ValueTask.FromResult<EquipmentDefinition?>(new(itemId == Target + 108 ? 80 : 85, 85, 4,
                itemId <= Target + 104 ? "weapon" : "coat", null));
        public EpicPieceShopTerms Read() => new(5, 10, 3, 2, 5, 100_000);
    }
}
