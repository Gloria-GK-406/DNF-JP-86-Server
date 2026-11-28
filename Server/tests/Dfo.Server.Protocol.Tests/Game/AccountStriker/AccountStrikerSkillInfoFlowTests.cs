using System.Buffers.Binary;
using Dfo.Server.Abstractions.Hosting;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application;
using Dfo.Server.Application.Users;
using Dfo.Server.Data.Networking;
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

    private sealed class ServerFixture : IAsyncDisposable
    {
        private const ushort SkillInfo = 0x01E5;
        private readonly string path = Path.Combine(Path.GetTempPath(), $"dfo-striker-skill-info-{Guid.NewGuid():N}.db");
        private readonly ServiceProvider services;

        public RecordedOutbound Output { get; }

        public ServerFixture()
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

        public Task QueryAsync(NetworkConnectionId connection, byte[] body, bool fresh = true)
        {
            var metadata = new GameMessageMetadata(1, SkillInfo, 0, 1)
            {
                InboundOrdinal = 1, SequenceIsFresh = fresh,
            };
            var decoder = services.GetRequiredService<GameMessageDecoderRegistry>().Find(1, SkillInfo);
            Assert.NotNull(decoder);
            var request = decoder.Decode(metadata.WithRawBody(body), body);
            Assert.NotNull(request);
            return services.GetRequiredService<INetworkMessageDispatcher>()
                .DispatchAsync(new NetworkDispatchContext(Output.Connections.Add(connection)), request, default).AsTask();
        }

        public byte[] Reply(NetworkConnectionId connection, bool clear = true)
        {
            var frame = Assert.Single(Output.Entries, entry => entry.Connection.ConnectionId == connection).Frames.ToArray();
            if (clear)
                Output.Clear();
            Assert.Equal((byte)1, frame[0]);
            Assert.Equal(SkillInfo, BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)));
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

        private sealed class NoListener : IGameServerReadiness
        {
            public bool NetworkEnabled => false;
            public bool IsReady => false;
        }
    }
}
