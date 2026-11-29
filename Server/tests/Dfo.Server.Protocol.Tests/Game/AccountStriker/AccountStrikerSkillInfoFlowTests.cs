using System.Buffers.Binary;
using Dfo.Server.Abstractions.Hosting;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application;
using Dfo.Server.Application.Users;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;
using Dfo.Server.Infrastructure;
using Dfo.Server.Networking;
using Dfo.Server.Networking.Framing;
using Dfo.Server.Networking.Runtime;
using Dfo.Server.Persistence;
using Dfo.Server.Persistence.Database;
using Dfo.Server.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Tests.Game.AccountStriker;

public sealed class AccountStrikerSkillInfoFlowTests
{
    [Fact]
    public async Task Roster_position_selects_the_offline_characters_active_pve_build_after_reconnect()
    {
        await using var server = new ServerFixture();
        var first = server.Connect("first", account: 1, character: 11);
        await server.QueryAsync(first.ConnectionId, [1, 0]);
        Assert.Equal(new byte[] { 1, 1, 0, 3, 0x12, 2, 4, 0x34, 0x12, 0, 5, 0x35, 0x12, 7 },
            server.Reply(first.ConnectionId));

        server.Disconnect(first);
        await server.ExecuteSqlAsync("UPDATE characters SET active_skill_build=0 WHERE character_id=19");
        var reconnect = server.Connect("reconnect", account: 1, character: 11);
        await server.QueryAsync(reconnect.ConnectionId, [1, 0]);
        Assert.Equal(new byte[] { 1, 1, 0, 3, 0x12, 1, 2, 91, 0, 3 },
            server.Reply(reconnect.ConnectionId));

        await server.ExecuteSqlAsync("UPDATE characters SET delete_flag=1 WHERE character_id=19");
        await server.QueryAsync(reconnect.ConnectionId, [1, 0]);
        Assert.Equal(new byte[] { 0, 0 }, server.Reply(reconnect.ConnectionId));
    }

    [Fact]
    public async Task Parallel_requests_stay_on_their_own_accounts_and_stale_requests_are_dropped()
    {
        await using var server = new ServerFixture();
        var first = server.Connect("first", account: 1, character: 11);
        var other = server.Connect("other", account: 2, character: 21);

        await Task.WhenAll(server.QueryAsync(first.ConnectionId, [1, 0]), server.QueryAsync(other.ConnectionId, [1, 0]));
        Assert.Equal(new byte[] { 1, 1, 0, 3, 0x12, 2, 4, 0x34, 0x12, 0, 5, 0x35, 0x12, 7 },
            server.Reply(first.ConnectionId, clear: false));
        Assert.Equal(new byte[] { 1, 1, 0, 4, 0x11, 1, 3, 44, 0, 5 },
            server.Reply(other.ConnectionId));

        await server.QueryAsync(first.ConnectionId, [1, 0], fresh: false);
        Assert.Empty(server.Output.Entries);
    }

    [Fact]
    public async Task Malformed_self_out_of_bounds_and_unselected_requests_return_only_the_failure_envelope()
    {
        await using var server = new ServerFixture();
        var requester = server.Connect("first", account: 1, character: 11);
        byte[][] rejectedBodies = [[], [1], [1, 0, 0], [0, 0], [1, 1], [9, 0]];
        foreach (var body in rejectedBodies)
        {
            await server.QueryAsync(requester.ConnectionId, body);
            Assert.Equal(new byte[] { 0, 0 }, server.Reply(requester.ConnectionId));
        }

        var unselected = new NetworkConnectionId("unselected");
        await server.QueryAsync(unselected, [1, 0]);
        Assert.Equal(new byte[] { 0, 0 }, server.Reply(unselected));
    }

    [Fact]
    public async Task Selection_projects_a_named_striker_persists_for_reentry_and_clears_explicitly()
    {
        await using var server = new ServerFixture();
        var first = server.Connect("first", account: 1, character: 11);
        await server.SelectAsync(first.ConnectionId, [1, 0x35, 0x12]);
        var tag = server.Reply(first.ConnectionId, expectedType: 0x019F);
        Assert.Equal(new byte[] { 1, 0, 11, 0, 9, 0, 0, 0 }, tag[..8]);
        Assert.Equal("candidate", System.Text.Encoding.ASCII.GetString(tag.AsSpan(8, 9)));
        Assert.Equal(0x1235, BinaryPrimitives.ReadUInt16LittleEndian(tag.AsSpan(20)));
        Assert.Equal(88, BinaryPrimitives.ReadInt32LittleEndian(tag.AsSpan(22)));
        Assert.Equal(new byte[] { 0x6F, 0, 0, 0, 0 }, tag[^5..]);

        await server.SelectAsync(first.ConnectionId, [1, 0x34, 0x12]);
        Assert.Equal(new byte[] { 0, 0 }, server.Reply(first.ConnectionId, expectedType: 0x01E8));
        Assert.Equal(0x1235, await server.ReadSelectedSkillAsync());

        server.Disconnect(first);
        var next = server.Connect("second", account: 1, character: 11);
        var projected = await server.ReadProjectionAsync();
        Assert.Equal(0x1235, Assert.Single(projected).SkillId);

        await server.ExecuteSqlAsync("UPDATE characters SET active_skill_build=0 WHERE character_id=19");
        Assert.Empty(await server.ReadProjectionAsync());

        await server.SelectAsync(next.ConnectionId, [1, 91, 0]);
        Assert.NotEmpty(server.Reply(next.ConnectionId, expectedType: 0x019F));
        Assert.Equal(91, await server.ReadSelectedSkillAsync());

        await server.SelectAsync(next.ConnectionId, [0, 0, 0]);
        Assert.Equal(new byte[] { 0, 0 }, server.Reply(next.ConnectionId, expectedType: 0x019F));
        Assert.Null(await server.ReadSelectedSkillAsync());
    }

    [Fact]
    public async Task Default_avatars_fill_only_empty_slots_in_the_support_projection()
    {
        await using var server = new ServerFixture(withSupportEquipment: true);
        var player = server.Connect("first", account: 1, character: 11);
        await server.SelectAsync(player.ConnectionId, [1, 0x35, 0x12]);
        var body = server.Reply(player.ConnectionId, expectedType: 0x019F);
        Assert.Equal(2, body[114]); // A u8 equipment count follows the 88-byte combat block.

        var projected = Assert.Single(await server.ReadProjectionAsync()).SupportProjection!;
        var items = Assert.Single(projected.Inventory.Containers).Items;
        Assert.Collection(items,
            item =>
            {
                Assert.Equal(0, item.SlotIndex);
                Assert.NotNull(item.Identity);
                Assert.Equal(4100, item.Core!.ItemId);
            },
            item =>
            {
                Assert.Equal(1, item.SlotIndex);
                Assert.Null(item.Identity);
                Assert.Equal(4201, item.Core!.ItemId);
                Assert.Equal(new byte[30], item.AvatarDetail!.JewelSocket);
            });
    }

    [Fact]
    public async Task A21_refuses_an_unencodable_page_without_replacing_a_saved_selection()
    {
        await using var server = new ServerFixture();
        var player = server.Connect("first", account: 1, character: 11);
        await server.SelectAsync(player.ConnectionId, [1, 0x35, 0x12]);
        Assert.NotEmpty(server.Reply(player.ConnectionId, expectedType: 0x019F));
        await server.ExecuteSqlAsync("""
            UPDATE character_skills SET level=1 WHERE character_id=19 AND skill_id=4660;
            INSERT INTO character_skills(character_id,mode,page_index,slot,skill_id,level)
            VALUES(19,'pve',1,256,70000,1);
            """);

        await server.SelectAsync(player.ConnectionId, [1, 0x34, 0x12]);
        Assert.Equal(new byte[] { 0, 0 }, server.Reply(player.ConnectionId, expectedType: 0x01E8));
        Assert.Equal(4661, await server.ReadSelectedSkillAsync());
        var domainProjection = Assert.Single(await server.ReadProjectionAsync()).SupportProjection!;
        Assert.Contains(domainProjection.SkillPage.Skills, skill => skill.SkillId == 70000);
    }

    [Fact]
    public async Task Concurrent_replacements_publish_and_persist_the_same_final_selection()
    {
        await using var server = new ServerFixture();
        var first = server.Connect("first", account: 1, character: 11);
        var other = server.Connect("other", account: 2, character: 21);
        await server.ExecuteSqlAsync("UPDATE character_skills SET level=1 WHERE character_id=19 AND skill_id=4660");

        await Task.WhenAll(
            Task.Run(() => server.SelectAsync(first.ConnectionId, [1, 0x34, 0x12])),
            Task.Run(() => server.SelectAsync(first.ConnectionId, [1, 0x35, 0x12])),
            Task.Run(() => server.SelectAsync(other.ConnectionId, [1, 44, 0])));

        var replies = server.Output.Entries.Where(entry => entry.Connection.ConnectionId == first.ConnectionId)
            .Select(entry => entry.Frames.ToArray()).ToArray();
        Assert.Equal(2, replies.Length);
        Assert.All(replies, frame => Assert.Equal(0x019F, BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1))));
        var lastSkill = BinaryPrimitives.ReadUInt16LittleEndian(replies[^1].AsSpan(GameServerFrameEncoder.HeaderLength + 20));
        Assert.Equal(lastSkill, await server.ReadSelectedSkillAsync());
        Assert.Equal(44, await server.ReadSelectedSkillAsync(owner: 21));

        await server.SelectAsync(first.ConnectionId, [1, 44, 0]);
        Assert.Equal(lastSkill, await server.ReadSelectedSkillAsync());
        Assert.Equal(44, await server.ReadSelectedSkillAsync(owner: 21));
    }

    private sealed class ServerFixture : IAsyncDisposable
    {
        private const ushort SkillInfo = 0x01E5;
        private readonly string path = Path.Combine(Path.GetTempPath(), $"dfo-striker-skill-info-{Guid.NewGuid():N}.db");
        private readonly ServiceProvider services;

        public RecordedOutbound Output { get; }

        public ServerFixture(bool withSupportEquipment = false)
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:Path"] = path,
                ["Networking:Enabled"] = "false",
            }).Build();
            var registration = new ServiceCollection();
            registration.AddLogging();
            registration.AddSingleton<IGameServerReadiness, NoListener>();
            new ApplicationModule().ConfigureServices(registration, configuration);
            new InfrastructureModule().ConfigureServices(registration, configuration);
            new PersistenceModule().ConfigureServices(registration, configuration);
            new NetworkingModule().ConfigureServices(registration, configuration);
            new ProtocolModule().ConfigureServices(registration, configuration);
            registration.AddSingleton<IAccountStrikerDefinitionSource>(new StrikerFixtureContent(withSupportEquipment));
            var support = SelectCharacter.SelectCharacterPayloadTestData.CreateComplete();
            registration.AddSingleton(TestRequired.Absent<ICharacterEntryStateDomainService>((_, args) =>
                ValueTask.FromResult(support.CharacterEntry with { CharacterId = (CharacterId)args![1]! })));
            var equipment = withSupportEquipment
                ? new InventoryItemState(new ItemIdentity(1), 0, StackableItemCore.Create(8, 4100, 0),
                    new InventoryAvatarDetailState(0, 0, new byte[30], 0, 0, 0))
                : null;
            registration.AddSingleton(TestRequired.Absent<ICharacterInventoryEntryDomainService>((_, args) =>
                ValueTask.FromResult(support.CharacterInventory with
                {
                    CharacterId = (CharacterId)args![1]!,
                    Containers = equipment is null ? [] : [new(InventoryContainerType.Equipment, 0, [equipment])],
                })));
            Output = RecordedOutbound.AddTo(registration);
            services = registration.BuildServiceProvider();
            _ = services.GetRequiredService<SqliteDatabase>();
            ExecuteSqlAsync("""
                INSERT INTO accounts(account_id,m_id) VALUES(1,'first'),(2,'other');
                INSERT INTO characters(character_id,account_id,name,slot_index,job,grow_type,delete_flag,active_skill_build)
                VALUES(11,1,'owner',0,0,0,0,0), (14,1,'deleted',4,6,0,1,0),
                      (19,1,'candidate',9,3,18,0,1), (21,2,'other-owner',0,0,0,0,0),
                      (28,2,'other-candidate',7,4,17,0,0);
                INSERT INTO character_skill_builds VALUES(19,0,1),(19,1,1);
                INSERT INTO character_skills(character_id,mode,page_index,slot,skill_id,level)
                VALUES(19,'pve',0,2,91,3), (19,'pve',1,4,4660,0), (19,'pve',1,5,4661,7),
                      (19,'pvp',1,4,99,9), (14,'pve',0,3,201,1), (28,'pve',0,3,44,5);
                """).GetAwaiter().GetResult();
        }

        public SelectedSessionIdentity Connect(string connection, int account, int character)
        {
            var registry = services.GetRequiredService<OnlineStateRegistry>();
            var context = Output.Connections.Add(new NetworkConnectionId(connection));
            TestGameplay.Run(services, () => registry.RegisterConnection(context));
            return services.GetRequiredService<ISelectedSessionDomainService>().InWorld(
                registry, new(account), new(character), connection);
        }

        public void Disconnect(SelectedSessionIdentity session) =>
            TestGameplay.Run(services, () => services.GetRequiredService<ISelectedSessionDomainService>().ReleaseExact(session));

        public Task QueryAsync(NetworkConnectionId connection, byte[] body, bool fresh = true) =>
            DispatchAsync(connection, body, SkillInfo, fresh);

        private Task DispatchAsync(NetworkConnectionId connection, byte[] body, ushort type, bool fresh)
        {
            var metadata = new GameMessageMetadata(1, type, 0, 1)
            {
                InboundOrdinal = 1, SequenceIsFresh = fresh,
            };
            var decoder = services.GetRequiredService<GameMessageDecoderRegistry>().Find(1, type);
            Assert.NotNull(decoder);
            var request = decoder.Decode(metadata.WithRawBody(body), body);
            Assert.NotNull(request);
            return services.GetRequiredService<INetworkMessageDispatcher>()
                .DispatchAsync(new NetworkDispatchContext(Output.Connections.Add(connection)), request, default).AsTask();
        }

        public byte[] Reply(NetworkConnectionId connection, bool clear = true, ushort expectedType = SkillInfo)
        {
            var frame = Assert.Single(Output.Entries, entry => entry.Connection.ConnectionId == connection).Frames.ToArray();
            if (clear)
                Output.Clear();
            Assert.Equal(expectedType == 0x019F ? (byte)0 : (byte)1, frame[0]);
            Assert.Equal(expectedType, BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)));
            return frame[GameServerFrameEncoder.HeaderLength..];
        }

        public async Task ExecuteSqlAsync(string sql)
        {
            await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = path,
                Pooling = false,
            }.ToString());
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            await command.ExecuteNonQueryAsync();
        }

        public async ValueTask DisposeAsync()
        {
            await services.DisposeAsync();
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path }.ToString());
            SqliteConnection.ClearPool(connection);
            using var readOnly = new SqliteConnection(new SqliteConnectionStringBuilder(connection.ConnectionString)
            {
                Mode = SqliteOpenMode.ReadOnly,
            }.ToString());
            SqliteConnection.ClearPool(readOnly);
            File.Delete(path);
        }

        public Task SelectAsync(NetworkConnectionId connection, byte[] body) =>
            DispatchAsync(connection, body, type: 0x01E8, fresh: true);

        public async Task<int?> ReadSelectedSkillAsync(int owner = 11)
        {
            await using var connection = new SqliteConnection(
                new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT skill_id FROM character_mercenary_support WHERE owner_character_id=@owner";
            command.Parameters.AddWithValue("@owner", owner);
            return await command.ExecuteScalarAsync() is long skill ? checked((int)skill) : null;
        }

        public async Task<IReadOnlyList<AccountCharacterRelationEntryState>> ReadProjectionAsync()
        {
            var account = new AccountId(1);
            var roster = await services.GetRequiredService<ICharacterRosterDomainService>().GetAccountRosterAsync(account, default);
            var skill = await ReadSelectedSkillAsync() ?? throw new InvalidOperationException("Selection missing");
            var seed = SelectCharacter.SelectCharacterPayloadTestData.CreateComplete().Account;
            var saved = seed with
            {
                AccountId = account,
                Relations = seed.Relations with
                {
                    CharacterRelations = [new(new(11), 0, new(19), skill, 0)],
                },
            };
            var result = await services.GetRequiredService<IAccountStrikerSelectionDomainService>()
                .CompleteEntryAsync(roster, new(11), saved, DateTimeOffset.UnixEpoch, default);
            return result.Relations.CharacterRelations;
        }

        private sealed class StrikerFixtureContent(bool withSupportEquipment) : IAccountStrikerDefinitionSource
        {
            public AccountStrikerDefinition Load() => new(1, 1,
                new Dictionary<(int, int, int), int>
                {
                    [(3, 2, 4660)] = 1, [(3, 2, 4661)] = 2, [(3, 2, 91)] = 3, [(4, 1, 44)] = 4,
                },
                new Dictionary<(int, int), IReadOnlyList<int>>
                {
                    [(3, 2)] = withSupportEquipment ? [4200, 4201] : [],
                });
        }

        private sealed class NoListener : IGameServerReadiness
        {
            public bool NetworkEnabled => false;
            public bool IsReady => false;
        }
    }
}
