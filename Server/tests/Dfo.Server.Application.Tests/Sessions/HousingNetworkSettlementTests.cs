using System.Buffers.Binary;
using System.Text.Json;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Tests.Inventory;
using Dfo.Server.Application.Tests.Marriage;
using Dfo.Server.Application.Tests.World;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Application.Users;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Marriage;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Networking.Runtime;
using Dfo.Server.Protocol.Game.BuyItem;
using Dfo.Server.Protocol.Game.DeleteCharacter;
using Dfo.Server.Protocol.Game.MarriageHousing;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Testing;

namespace Dfo.Server.Application.Tests.Sessions;

public sealed partial class HousingNetworkSettlementTests
{
    internal static async Task<Guid> Marry(ShopFixture f)
    {
        return await TestGameplay.RunAsync(f.Services, async () =>
        {
            f.Sql("INSERT INTO accounts(account_id,m_id) VALUES(2,'house-peer'); INSERT INTO characters(character_id,account_id,name,job,level,slot_index) VALUES(3,2,'peer',0,50,0)");
            var peer = SelectedSessionIdentity.Create(new(2), new(3), new("offline-peer"), 1, 10011);
            var now = f.Clock.GetUtcNow(); var p = new MarriageProposal(Guid.NewGuid(), f.Session, peer, MarriageProposalState.Pending, 1, now, now.AddMinutes(1));
            var c = new MarriageCeremony(Guid.NewGuid(), p.Id, f.Session, peer, 0, 0, MarriageCeremonyState.Pending, 1, now, now.AddMinutes(1));
            await using (var tx = f.Services.GetRequiredService<DomainTransactionScope>().Begin())
            {
                var proposals = f.Services.GetRequiredService<IMarriageProposalDomainStore>(); await proposals.CreateAsync(p, default); await proposals.TransitionAsync(p, MarriageProposalState.Engaged, 0, default);
                await f.Services.GetRequiredService<IMarriageCeremonyDomainStore>().CreateAsync(c, default);
                var weddings = f.Services.GetRequiredService<IMarriageWeddingDomainStore>(); await weddings.CreateAsync(new(c, MarriageWeddingPhase.Preparing, 0), default); await weddings.FinishAsync(c.Id, MarriageWeddingPhase.Completed, now, default);
                await tx.CommitAsync(default);
            }
            f.Sql($"INSERT INTO marriage_relations(id,stage,revision,stage_since,ceremony_id) VALUES('{p.Id:N}',4,1,{now.ToUnixTimeMilliseconds()},'{c.Id:N}'); UPDATE character_stats SET carried_gold=1000000 WHERE character_id=1");
            await using (var tx = f.Services.GetRequiredService<DomainTransactionScope>().Begin())
            { await f.Services.GetRequiredService<IMarriageHousingDomainService>().InitializeAsync(f.Session.AccountId, f.Session.CharacterId, default); await tx.CommitAsync(default); }
            f.Sql("UPDATE marriage_personal_points SET points=100 WHERE character_id=1");
            var room = (await f.Services.GetRequiredService<IMarriageHousingQueryDomainService>().ReadAsync(f.Session.AccountId, f.Session.CharacterId, default))!;
            f.Services.GetRequiredService<ITownAreaDomainService>().TransferExact(f.Session, new(1, 101, 0, room.Instance), new(101, 0, 900, 250, 5), true);
            return p.Id;
        });
    }
    internal static ShopFixture Fixture(Action<IServiceCollection>? configure = null) => new(s =>
    {
        s.AddSingleton<IMarriageHousingContentSource, MarriageHousingTests.Content>();
        s.AddSingleton<INpcShopDefinitionSource, MarriageHousingTests.Content>();
        s.AddSingleton<IItemPlacementDefinitionSource, MarriageHousingTests.Content>();
        s.AddSingleton<IMarriageCapsuleContentSource, MarriageHousingTests.CapsuleContent>();
        configure?.Invoke(s);
    });

    [Theory]
    [InlineData(1, true)]
    [InlineData(4, true)]
    [InlineData(4, false)]
    public async Task Deleting_spouse_releases_the_relationship_and_refreshes_only_the_online_survivor(
        int originalStage, bool survivorOnline)
    {
        using var f = Fixture();
        var relation = await Marry(f);
        f.Sql($"UPDATE marriage_relations SET stage={originalStage}, "
            + $"ceremony_id=CASE WHEN {originalStage}=4 THEN ceremony_id END WHERE id='{relation:N}'; "
            + $"INSERT INTO marriage_housing_storage VALUES('{relation:N}',0,10002688,1);");
        var connection = DeletingAccountConnection(f, survivorOnline);

        await DeleteSpouseAsync(f, connection);

        Assert.Equal(1, f.Scalar("SELECT delete_flag FROM characters WHERE character_id=3"));
        Assert.Equal((int)MarriageStage.Closed, f.Scalar("SELECT stage FROM marriage_relations"));
        Assert.Equal(0, f.Scalar("SELECT COUNT(*) FROM marriage_proposal_participants WHERE active=1"));
        Assert.Equal(1, f.Scalar("SELECT count(*) FROM marriage_housing_storage"));
        Assert.Equal(1000000, f.Gold);
        Assert.Null(await f.Services.GetRequiredService<IMarriageHousingQueryDomainService>()
            .ReadAsync(f.Session.AccountId, f.Session.CharacterId, default));
        var snapshot = await f.Services.GetRequiredService<IMarriageQueryDomainService>()
            .SnapshotAsync(f.Session.AccountId, f.Session.CharacterId, default);
        Assert.False(snapshot.IsEngaged);

        var frames = f.Sender.Outbound.Entries.Where(x => !x.IsClose && x.Connection.ConnectionId == f.Session.ConnectionId)
            .SelectMany(f.Sender.Outbound.FramesOf).ToArray();
        if (survivorOnline)
        {
            var state = Assert.Single(frames, frame => frame[0] == 0 && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == 0x03D0);
            Assert.Equal(new byte[15], state[15..]);
        }
        else Assert.Empty(frames);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Deleting_spouse_returns_the_survivor_from_the_couple_room_and_retires_bound_quests(bool rememberReturn)
    {
        using var f = Fixture(services => services
            .AddSingleton<ITownDefinitionSource, ChurchTestTowns>()
            .AddSingleton<ISelectedCharacterCurrentViewDomainService, EntryFailureProbe.CompleteView>());
        var relation = await Marry(f);
        var connection = DeletingAccountConnection(f, true, stayInHousing: true);
        var returnPosition = new CharacterPositionState(2, 0, 101, 201, 5);
        var housingSessions = f.Services.GetRequiredService<IMarriageHousingSessionDomainService>();
        if (rememberReturn)
            TestGameplay.Run(f.Services, () => housingSessions.RememberReturn(f.Session, returnPosition));
        else
            await TestGameplay.RunAsync(f.Services, async () =>
            {
                await using var tx = f.Services.GetRequiredService<DomainTransactionScope>().Begin();
                await f.Services.GetRequiredService<Dfo.Server.Abstractions.Characters.ICharacterLocationDomainService>()
                    .PersistAsync(f.Session.AccountId, f.Session.CharacterId, returnPosition, default);
                await tx.CommitAsync(default);
            });
        f.Sql($"INSERT INTO marriage_quest_bindings VALUES(1,20737,'{relation:N}',0), (1,20738,'{relation:N}',0); "
            + "INSERT INTO character_invisible_flags(character_id,slot_index,flag_value) VALUES(1,20737,1),(1,42,1); "
            + "INSERT INTO character_active_quests(character_id,slot,quest_id) VALUES(1,1,20738); "
            + "INSERT INTO character_quest_notify_selections(character_id,slot_index,quest_id) VALUES(1,0,20738);");

        await DeleteSpouseAsync(f, connection);

        var standing = f.Services.GetRequiredService<ITownAreaDomainService>().Find(f.Session.CharacterId)!;
        Assert.Equal((returnPosition.TownId, returnPosition.AreaId, returnPosition.X, returnPosition.Y),
            (standing.Position.TownId, standing.Position.AreaId, standing.Position.X, standing.Position.Y));
        Assert.Null(housingSessions.ReturnFor(f.Session));
        Assert.Equal(1, f.Scalar("SELECT count(*) FROM character_invisible_flags WHERE character_id=1 AND slot_index=42"));
        Assert.Equal(0, f.Scalar("SELECT count(*) FROM character_invisible_flags WHERE character_id=1 AND slot_index=20737"));
        Assert.Equal(0, f.Scalar("SELECT count(*) FROM character_active_quests WHERE character_id=1 AND quest_id=20738"));
        Assert.Equal(0, f.Scalar("SELECT count(*) FROM character_quest_notify_selections WHERE character_id=1 AND quest_id=20738"));

        var frames = f.Sender.Outbound.Entries.Where(x => !x.IsClose && x.Connection.ConnectionId == f.Session.ConnectionId)
            .SelectMany(f.Sender.Outbound.FramesOf).Where(frame => frame[0] == 0).ToArray();
        var types = frames.Select(frame => BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1))).ToArray();
        Assert.Contains((ushort)0x0017, types);
        Assert.Equal(new ushort[] { 0x03D8, 0x03D0 }, types.Where(type => type is 0x03D8 or 0x03D0));
        Assert.Empty(f.Sender.Outbound.Closes);
    }

    [Fact]
    public async Task A_failed_marriage_transition_rolls_back_character_deletion()
    {
        using var f = Fixture();
        await Marry(f);
        var connection = DeletingAccountConnection(f, false);
        f.Sql("""
            CREATE TRIGGER block_marriage_close BEFORE UPDATE OF stage ON marriage_relations WHEN NEW.stage=5
            BEGIN SELECT RAISE(ABORT,'test marriage close failed'); END;
            """);

        await Assert.ThrowsAsync<Microsoft.Data.Sqlite.SqliteException>(() => DeleteSpouseAsync(f, connection));

        Assert.Equal(0, f.Scalar("SELECT delete_flag FROM characters WHERE character_id=3"));
        Assert.Equal((int)MarriageStage.Married, f.Scalar("SELECT stage FROM marriage_relations"));
        Assert.Equal(2, f.Scalar("SELECT COUNT(*) FROM marriage_proposal_participants WHERE active=1"));
    }

    private static NetworkConnectionContext DeletingAccountConnection(ShopFixture f, bool survivorOnline, bool stayInHousing = false)
    {
        var connection = new NetworkConnectionContext(new("spouse-at-roster"), NetworkEndpointKind.Game, 10011);
        f.Sender.Outbound.Connections.Add(connection);
        TestGameplay.Run(f.Services, () =>
        {
            var registry = f.Services.GetRequiredService<OnlineStateRegistry>();
            registry.Authenticate(registry.RegisterConnection(connection).OnlineUserId, new(2));
            if (!survivorOnline) f.Services.GetRequiredService<ISelectedSessionDomainService>().ReleaseExact(f.Session);
            else if (!stayInHousing)
            {
                var position = new CharacterPositionState(2, 0, 100, 200, 5);
                f.Services.GetRequiredService<ITownAreaDomainService>()
                    .TransferExact(f.Session, new(1, 2, 0), position, true);
            }
        });
        return connection;
    }

    private static async Task DeleteSpouseAsync(ShopFixture f, NetworkConnectionContext connection) =>
        await f.Services.GetRequiredService<INetworkMessageDispatcher>().DispatchAsync(new(connection),
            new DeleteCharacterRequest(new GameMessageMetadata(1, 6, 0, 1), 0, "peer"u8.ToArray()), default);

    [Fact]
    public async Task Harvest_with_deleted_spouse_refuses_without_closing_or_settling()
    {
        using var f = Fixture();
        var relation = await Marry(f);
        var now = f.Clock.GetUtcNow();
        var tree = new HousingTree(Guid.NewGuid(), 1, now, now.AddDays(30), 30, 0, 0, 0, 1);
        f.Sql($"INSERT INTO marriage_housing_trees VALUES('{relation:N}','{JsonSerializer.Serialize(tree)}'); "
            + "UPDATE characters SET delete_flag=1 WHERE character_id=3;");

        var dispatch = f.Services.GetRequiredService<INetworkMessageDispatcher>();
        var counter = new GameInboundFrameCounter();
        for (ushort sequence = 1; sequence <= 2; sequence++)
        {
            f.Sender.Outbound.Clear();
            var (ordinal, fresh) = counter.Observe(sequence);
            var metadata = new GameMessageMetadata(1, 0x0402, 0, sequence)
                { InboundOrdinal = ordinal, SequenceIsFresh = fresh };
            await dispatch.DispatchAsync(new(f.Connection),
                new HousingNetworkRequest(metadata.WithRawBody([]), 0x0402, new(HousingAction.Harvest)), default);

            var reply = Assert.Single(f.Sender.Outbound.Frames);
            Assert.Equal((byte)1, reply[0]);
            Assert.Equal(0x0402, BinaryPrimitives.ReadUInt16LittleEndian(reply.AsSpan(1)));
            Assert.Equal((byte)1, reply[15]);
            Assert.Equal(-5, BinaryPrimitives.ReadInt32LittleEndian(reply.AsSpan(16)));
            Assert.Empty(f.Sender.Outbound.Closes);
        }

        Assert.Equal(0, f.Scalar("SELECT COUNT(*) FROM mailbox_messages"));
        Assert.Equal(0, f.Scalar("SELECT COUNT(*) FROM marriage_housing_harvests"));
        Assert.Equal((int)MarriageStage.Married, f.Scalar("SELECT stage FROM marriage_relations"));
        var housing = f.Services.GetRequiredService<IMarriageHousingQueryDomainService>();
        Assert.Equal(tree, (await housing.ReadAsync(f.Session.AccountId, f.Session.CharacterId, default))!.Tree);
    }

    [Fact]
    public async Task Full_bag_purchase_rolls_back_gold_and_points_returns_native_failure_and_allows_the_next_request()
    {
        using var f = Fixture(); await Marry(f);
        foreach (var slot in Enumerable.Range(3, 6).Concat(Enumerable.Range(65, 55))) await f.Seed(slot, 1000, 1000);
        var counter = new GameInboundFrameCounter();
        var (ordinal, fresh) = counter.Observe(1); var body = new byte[16];
        BinaryPrimitives.WriteInt32LittleEndian(body, 10002611); BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(4), 1);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(8), 1207); BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(12), 20011);
        var message = new HousingBuyItemRequest((new GameMessageMetadata(1, 0x0015, 0, 1) { InboundOrdinal = ordinal, SequenceIsFresh = fresh }).WithRawBody(body), 10002611, 1, 1207, 20011);
        await f.Services.GetRequiredService<INetworkMessageDispatcher>().DispatchAsync(new(f.Connection), message, default);
        Assert.Equal(1000000, f.Gold); Assert.Equal(100, f.Scalar("SELECT points FROM marriage_personal_points WHERE character_id=1")); Assert.Equal(0, f.Count(10002611));
        var refusal = Assert.Single(f.Sender.Messages.OfType<BuyItemResponse>()); Assert.Null(refusal.Receipt); Assert.Equal(4, refusal.ErrorCode);
        // A business refusal must not fence the session as an uncertain durable settlement.
        var (_, nextFresh) = counter.Observe(2); Assert.True(nextFresh);
        Assert.NotNull(await f.Services.GetRequiredService<IMarriageHousingQueryDomainService>().ReadAsync(f.Session.AccountId, f.Session.CharacterId, default));
        await Dfo.Server.Application.Tests.Game.SelectionInitializationTestDriver.InitializeAsync(f.Services, f.Session);
    }
    [Fact]
    public async Task Lost_furniture_purchase_ack_replays_current_storage_without_a_second_charge()
    {
        using var f = Fixture(); await Marry(f);
        var counter = new GameInboundFrameCounter();
        HousingBuyItemRequest Request()
        {
            var (ordinal, fresh) = counter.Observe(1); var b = new byte[16]; BinaryPrimitives.WriteInt32LittleEndian(b, 10002688); BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(4), 1); BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(8), 1206); BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(12), 20011);
            return new((new GameMessageMetadata(1, 0x0015, 0, 1) { InboundOrdinal = ordinal, SequenceIsFresh = fresh }).WithRawBody(b), 10002688, 1, 1206, 20011);
        }
        var dispatch = f.Services.GetRequiredService<INetworkMessageDispatcher>(); f.Sender.FailBatch = true;
        await dispatch.DispatchAsync(new(f.Connection), Request(), default);
        Assert.Equal(98, f.Scalar("SELECT points FROM marriage_personal_points WHERE character_id=1")); Assert.Equal(1, f.Scalar("SELECT SUM(count) FROM marriage_housing_storage"));
        f.Sender.FailBatch = false; f.Sender.Batches.Clear(); f.Sender.Messages.Clear();
        await dispatch.DispatchAsync(new(f.Connection), Request(), default);
        Assert.Equal(98, f.Scalar("SELECT points FROM marriage_personal_points WHERE character_id=1")); Assert.Equal(1, f.Scalar("SELECT SUM(count) FROM marriage_housing_storage"));
        Assert.Contains(f.Sender.Batches.SelectMany(x => x.Frames), b => b[0] == 0 && BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(1)) == 0x03D9);
        Assert.DoesNotContain(f.Sender.Messages, m => m is BuyItemResponse);
    }
}
