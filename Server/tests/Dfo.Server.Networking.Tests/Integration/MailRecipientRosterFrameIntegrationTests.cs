using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using Dfo.Server.Abstractions.Authentication;
using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Data.Authentication;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Infrastructure.Configuration;
using Dfo.Server.Networking.Framing;
using Dfo.Server.Networking.Runtime;
using Dfo.Server.Protocol;
using Dfo.Server.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using TouchSocketSessionClient = TouchSocket.Sockets.ITcpSessionClient;

namespace Dfo.Server.Networking.Tests.Integration;

public sealed class MailRecipientRosterFrameIntegrationTests
{
    [Fact]
    public async Task Header_group_queries_only_the_current_accounts_live_roster()
    {
        var ports = TestTcpPorts.Allocate(2);
        var gamePort = ports[1];
        var builder = Host.CreateApplicationBuilder(["--hostBuilder:reloadConfigOnChange=false"]);
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Networking:Enabled"] = "true",
            ["Networking:ChannelPort"] = ports[0].ToString(),
            ["Networking:GamePorts:0"] = gamePort.ToString(),
            ["Game:EndpointHost"] = "127.0.0.1",
        });
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<IServerConfigService>(new ServerConfigService(builder.Configuration));
        builder.Services.AddSingleton<IChannelCatalog>(StaticChannelCatalog.ForGamePort(gamePort));
        builder.Services.AddSingleton<IChannelScriptSource>(new NoChannelScript());
        builder.Services.AddSingleton(ChannelEntryOptions.Legacy);
        new ApplicationModule().ConfigureServices(builder.Services, builder.Configuration);
        builder.Services.AddSingleton<Dfo.Server.Abstractions.Hosting.IGameServerReadiness>(new TestCredentials.FixtureReadiness());
        new NetworkingModule().ConfigureServices(builder.Services, builder.Configuration);
        new ProtocolModule().ConfigureServices(builder.Services, builder.Configuration);

        using var host = TestInfrastructure.Build(builder);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var token = timeout.Token;
        await host.StartAsync(token);
        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(IPAddress.Loopback, gamePort, token);
            var stream = client.GetStream();
            _ = await ReadFrameAsync(stream, token);

            await stream.WriteAsync(ClientFrame(0x0314, 0x1234, 1, []), token);
            await stream.WriteAsync(ClientFrame(0x0003, 0x1235, 0, []), token);
            Assert.Equal(GameServerFrameEncoder.Encode(1, 0x0003, [1]), await ReadFrameAsync(stream, token));

            var connection = Assert.IsAssignableFrom<TouchSocketSessionClient>(
                host.Services.GetRequiredService<IGameTcpService>().GetClients().Single());
            var connectionId = new NetworkConnectionId($"Game:{connection.Id}");
            var online = host.Services.GetRequiredService<IOnlineUserQueryDomainService>();
            Assert.True(online.TryGetByConnection(connectionId, out var anonymous));
            Assert.Equal(AuthenticationStatus.Success, (await TestCredentials.RegisterAsync(
                host.Services, "mailwire", "test password", token)).Status);
            var ticket = await TestCredentials.LoginAsync(host.Services, "mailwire", "test password", token);
            Assert.Equal(AuthenticationStatus.Success, ticket.Status);
            var account = await TestGameplay.RunAsync(host.Services, async () =>
            {
                await using var transaction = host.Services.GetRequiredService<DomainTransactionScope>().Begin();
                var authenticated = await host.Services.GetRequiredService<IGameLoginAuthenticationDomainService>()
                    .AuthenticateSessionAsync(anonymous!.OnlineUserId, ticket.MId!, ticket.Ticket!, token);
                await transaction.CommitAsync(token);
                return authenticated;
            });
            Assert.NotNull(account);

            await using var database = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = host.DatabasePath }.ToString());
            await database.OpenAsync(token);
            using var sql = database.CreateCommand();
            sql.CommandText = """
                INSERT INTO accounts(account_id, m_id) VALUES (4001, 'other-fixture-account');
                INSERT INTO characters(character_id, account_id, slot_index, name, name_bytes, level, job, grow_type, delete_flag)
                VALUES (1, @account, 0, 'sender', NULL, 10, 0, 0, 0),
                       (2, @account, 2, 'legacy-display', X'E69C88', 42, 3, 1, 0),
                       (3, @account, 1, 'deleted', NULL, 10, 0, 0, 1),
                       (4, 4001, 0, 'another-account', NULL, 10, 0, 0, 0);
                """;
            sql.Parameters.AddWithValue("@account", account.Value.Value);
            await sql.ExecuteNonQueryAsync(token);
            TestGameplay.Run(host.Services, () =>
            {
                var sessions = host.Services.GetRequiredService<ISelectedSessionDomainService>();
                var session = SelectedSessionIdentity.Create(account.Value, new(1), connectionId,
                    online.GetRequired(anonymous!.OnlineUserId).Generation, gamePort);
                sessions.Select(session);
                sessions.EnterWorld(session);
            });

            sql.CommandText = "PRAGMA data_version;";
            var before = await sql.ExecuteScalarAsync(token);
            await stream.WriteAsync(ClientFrame(0x0314, 0x1236, 1, []), token);
            var local = await ReadFrameAsync(stream, token);
            Assert.Equal(GameServerFrameEncoder.Encode(0, 0x02CE,
                Convert.FromHexString("0102000000000600000073656E6465720000000003000000E69C88")), local);

            await stream.WriteAsync(ClientFrame(0x0314, 0x1237, 2, []), token);
            Assert.Equal(GameServerFrameEncoder.Encode(0, 0x02CE, [2, 0]), await ReadFrameAsync(stream, token));
            await stream.WriteAsync(ClientFrame(0x0314, 0x1238, 1, []), token);
            Assert.Equal(local, await ReadFrameAsync(stream, token));
            Assert.Equal(before, await sql.ExecuteScalarAsync(token));

            // The last DSTR is the selected name. The existing manual-name query accepts those bytes.
            await stream.WriteAsync(ClientFrame(0x0144, 0x1239, 0, local.AsSpan()[^7..]), token);
            Assert.Equal(GameServerFrameEncoder.Encode(1, 0x0144,
                Convert.FromHexString("0103000000E69C88002A0003010000")), await ReadFrameAsync(stream, token));
        }
        finally
        {
            await host.StopAsync(CancellationToken.None);
        }
    }

    private static byte[] ClientFrame(ushort type, ushort sequence, byte serverGroup, ReadOnlySpan<byte> body)
    {
        var frame = new byte[GameClientFrameRequestInfo.HeaderLength + body.Length];
        frame[0] = 1;
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(1), type);
        BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(3), frame.Length);
        frame[11] = serverGroup;
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(12), sequence);
        body.CopyTo(frame.AsSpan(GameClientFrameRequestInfo.HeaderLength));
        return frame;
    }

    private static async Task<byte[]> ReadFrameAsync(NetworkStream stream, CancellationToken token)
    {
        var header = new byte[GameServerFrameEncoder.HeaderLength];
        await stream.ReadExactlyAsync(header, token);
        var frame = new byte[BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(3))];
        header.CopyTo(frame, 0);
        await stream.ReadExactlyAsync(frame.AsMemory(header.Length), token);
        return frame;
    }
}
