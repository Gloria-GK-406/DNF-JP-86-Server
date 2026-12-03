using System.Buffers.Binary;
using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dfo.Server.Testing;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Host.Tests;

/// <summary>
/// Runs the packaged Host and owns the only mapping from advertised public tuples to loopback
/// listeners. Production configuration is deliberately not used as a client-side routing source.
/// </summary>
internal sealed partial class EndToEndHostHarness : IAsyncDisposable
{
    private const string ChannelHost = "203.0.113.10";
    private const string GameHost = "198.51.100.24";
    private const string FollowUpHost = "192.0.2.20";
    private const int AdvertisedChannelPort = 37101;
    private const int AdvertisedGamePort = 37102;
    private const int FollowUpConnectionPort = 37103;
    private const int FollowUpPortA = 37104;
    private const int FollowUpPortB = 37105;

    private readonly string directory;
    private readonly Process process;
    private readonly StringBuilder output;
    private readonly HttpClient http;
    private readonly IReadOnlyDictionary<AdvertisedEndpoint, IPEndPoint> routes;
    private readonly CancellationTokenSource timeout;

    private EndToEndHostHarness(
        string directory,
        Process process,
        StringBuilder output,
        HttpClient http,
        IReadOnlyDictionary<AdvertisedEndpoint, IPEndPoint> routes,
        CancellationTokenSource timeout)
    {
        this.directory = directory;
        this.process = process;
        this.output = output;
        this.http = http;
        this.routes = routes;
        this.timeout = timeout;
    }

    public static async Task<EndToEndHostHarness> StartAsync(string? databaseSnapshot = null,
        IReadOnlyDictionary<string, string>? configuration = null, TimeSpan? patience = null)
    {
        var directory = Path.Combine(Path.GetTempPath(), $"dfo-auth-e2e-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        if (databaseSnapshot is not null)
            File.Copy(databaseSnapshot, Path.Combine(directory, "whole-route.db"));
        var ports = GetAvailablePorts(5);
        var httpPort = ports[0];
        var channelListenerPort = ports[1];
        var gameListenerPort = ports[2];
        var secondGameListenerPort = ports[3];
        var saintHornListenerPort = ports[4];
        var output = new StringBuilder();
        var token = GateTestToken.New();
        var process = StartHost(
            directory,
            httpPort,
            channelListenerPort,
            gameListenerPort,
            secondGameListenerPort,
            saintHornListenerPort,
            token,
            output,
            configuration);
        var http = GateProbe.Client(new Uri($"http://127.0.0.1:{httpPort}"), token);
        var timeout = new CancellationTokenSource(patience ?? TimeSpan.FromSeconds(45));
        var routes = new Dictionary<AdvertisedEndpoint, IPEndPoint>
        {
            [new(ChannelHost, AdvertisedChannelPort)] =
                new(IPAddress.Loopback, channelListenerPort),
            [new(GameHost, AdvertisedGamePort)] =
                new(IPAddress.Loopback, gameListenerPort),
            [new(GameHost, AdvertisedGamePort + 1)] =
                new(IPAddress.Loopback, secondGameListenerPort),
            [new(GameHost, AdvertisedGamePort + 2)] =
                new(IPAddress.Loopback, saintHornListenerPort),
        };
        var harness = new EndToEndHostHarness(
            directory,
            process,
            output,
            http,
            routes,
            timeout);
        try
        {
            await harness.WaitForGateAsync();
            return harness;
        }
        catch
        {
            await harness.DisposeAsync();
            throw;
        }
    }

    public async Task VerifySuccessfulAdvertisedRouteAsync()
    {
        const string loginId = "whole-route-player";
        const string password = "whole route password";
        using var registration = await this.http.PostAsJsonAsync(
            GateProbe.Register,
            new { loginId, password },
            this.timeout.Token);
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);

        using var login = await this.http.PostAsJsonAsync(
            GateProbe.Login,
            new { loginId, password },
            this.timeout.Token);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var loginJson = JsonDocument.Parse(
            await login.Content.ReadAsStreamAsync(this.timeout.Token));
        var root = loginJson.RootElement;
        var mId = root.GetProperty("mId").GetString();
        Assert.Matches("^[0-9]{6}$", mId!);
        var ticket = root.GetProperty("ticket").GetString();
        Assert.NotNull(ticket);
        Assert.Matches("^[0-9A-F]{32}$", ticket);
        var advertisedChannel = ReadEndpoint(root.GetProperty("channel"));
        Assert.Equal(new AdvertisedEndpoint(ChannelHost, AdvertisedChannelPort), advertisedChannel);
        Assert.False(IPAddress.IsLoopback(IPAddress.Parse(advertisedChannel.Host)));

        using var channel = await this.ConnectThroughAdvertisedRouteAsync(advertisedChannel);
        var channelStream = channel.GetStream();
        await SendChannelRequestAsync(channelStream, 0x0B, this.timeout.Token);
        var connected = await ReadChannelFrameAsync(channelStream, this.timeout.Token);
        Assert.Equal(0x0C, connected.MessageNumber);
        var key = Encoding.ASCII.GetString(connected.Body, 4, 16).TrimEnd('\0');

        await SendChannelRequestAsync(channelStream, 0x09, this.timeout.Token);
        var script = await ReadChannelFrameAsync(channelStream, this.timeout.Token);
        Assert.Equal(0x0A, script.MessageNumber);
        Assert.Contains((byte)'[', DecryptChannelPayload(script.Body, key));

        await SendChannelRequestAsync(channelStream, 0x11, this.timeout.Token);
        var info = await ReadChannelFrameAsync(channelStream, this.timeout.Token);
        Assert.Equal(0x12, info.MessageNumber);
        var infoPlaintext = DecryptChannelPayload(info.Body, key);
        Assert.Equal(3, BinaryPrimitives.ReadInt32LittleEndian(infoPlaintext.AsSpan(2, 4)));
        var advertisedGame = new AdvertisedEndpoint(
            ReadFixedAscii(infoPlaintext.AsSpan(34, 16)),
            BinaryPrimitives.ReadInt32LittleEndian(infoPlaintext.AsSpan(50, 4)));
        Assert.Equal(new AdvertisedEndpoint(GameHost, AdvertisedGamePort), advertisedGame);
        Assert.False(IPAddress.IsLoopback(IPAddress.Parse(advertisedGame.Host)));

        // The only value allowed to choose this connection is the tuple decoded above. The
        // listener port is private to routes and is not exposed by this method.
        using var game = await this.ConnectThroughAdvertisedRouteAsync(advertisedGame);
        var gameStream = game.GetStream();
        var initialNotice = await ReadGameFrameAsync(gameStream, this.timeout.Token);
        Assert.Equal((byte)0x00, initialNotice.Command);
        Assert.Equal((ushort)0x0001, initialNotice.Type);

        await gameStream.WriteAsync(
            EncodeGameClientFrame(0x01, 0x0001, EncodeDStrings(mId!, ticket!)),
            this.timeout.Token);
        var loginResponse = await ReadGameFrameAsync(gameStream, this.timeout.Token);
        Assert.Equal((byte)0x01, loginResponse.Command);
        Assert.Equal((ushort)0x0001, loginResponse.Type);
        Assert.Equal((byte)0x01, loginResponse.Body[0]);
        Assert.Equal(FollowUpConnectionPort,
            BinaryPrimitives.ReadInt32LittleEndian(loginResponse.Body.AsSpan(5, 4)));
        var followUpHostLength = BinaryPrimitives.ReadInt32LittleEndian(
            loginResponse.Body.AsSpan(9, 4));
        var followUpHost = Encoding.ASCII.GetString(
            loginResponse.Body, 13, followUpHostLength);
        Assert.Equal(FollowUpHost, followUpHost);
        var followUpOffset = 13 + followUpHostLength;
        Assert.Equal(FollowUpPortA,
            BinaryPrimitives.ReadInt32LittleEndian(loginResponse.Body.AsSpan(followUpOffset, 4)));
        Assert.Equal(FollowUpPortB,
            BinaryPrimitives.ReadInt32LittleEndian(loginResponse.Body.AsSpan(followUpOffset + 4, 4)));
        Assert.NotEqual(ChannelHost, GameHost);
        Assert.NotEqual(GameHost, followUpHost);
        Assert.NotEqual(ChannelHost, followUpHost);

        ushort[] orderedNotifications = [0x00AD, 0x01C7, 0x00B7, 0x00B7, 0x0289, 0x01A1];
        foreach (var expectedType in orderedNotifications)
        {
            var notification = await ReadGameFrameAsync(gameStream, this.timeout.Token);
            Assert.Equal((byte)0x00, notification.Command);
            Assert.Equal(expectedType, notification.Type);
        }

        // This request can only succeed by resolving the AccountId published by the ticket
        // transaction for this same connection. It therefore supplies consumer-facing continuity
        // evidence instead of inspecting the registry implementation directly.
        await gameStream.WriteAsync(
            EncodeGameClientFrame(0x01, 0x0008, [0xFF, 0xFF, 0x02]),
            this.timeout.Token);
        var roster = await ReadGameFrameAsync(gameStream, this.timeout.Token);
        Assert.Equal((byte)0x00, roster.Command);
        Assert.Equal((ushort)0x0002, roster.Type);
        var hidden = await ReadGameFrameAsync(gameStream, this.timeout.Token);
        Assert.Equal((byte)0x01, hidden.Command);
        Assert.Equal((ushort)0x0286, hidden.Type);
        var honor = await ReadGameFrameAsync(gameStream, this.timeout.Token);
        Assert.Equal((byte)0x00, honor.Command);
        Assert.Equal((ushort)0x0289, honor.Type);

        var saintHornChannel = new AdvertisedEndpoint(
            ReadFixedAscii(infoPlaintext.AsSpan(34 + 2 * 48, 16)),
            BinaryPrimitives.ReadInt32LittleEndian(infoPlaintext.AsSpan(50 + 2 * 48, 4)));
        Assert.Equal("#ch.100", ReadFixedAscii(infoPlaintext.AsSpan(6 + 2 * 48, 20)));
        // The native client acknowledges EXIT before opening the next channel.
        await AcknowledgeExitAsync(game);
        // The next login may arrive before the old TCP close callback.
        using var switched = await LoginGameAsync(saintHornChannel, mId!, ticket!);
        await Assert.ThrowsAsync<EndOfStreamException>(async () =>
            await ReadGameFrameAsync(gameStream, this.timeout.Token));
        await AcknowledgeExitAsync(switched);
        switched.Dispose();
        using var reconnected = await LoginGameAsync(advertisedGame, mId!, ticket!);

        using var replacement = await this.http.PostAsJsonAsync(
            GateProbe.Login, new { loginId, password }, this.timeout.Token);
        Assert.Equal(HttpStatusCode.OK, replacement.StatusCode);
        using var replacementJson = JsonDocument.Parse(await replacement.Content.ReadAsStreamAsync(this.timeout.Token));
        await Assert.ThrowsAsync<EndOfStreamException>(async () =>
            await ReadGameFrameAsync(reconnected.GetStream(), this.timeout.Token));
        await AssertLoginRejectedAsync(advertisedGame, mId!, ticket!);
        var newMId = replacementJson.RootElement.GetProperty("mId").GetString()!;
        var newTicket = replacementJson.RootElement.GetProperty("ticket").GetString()!;
        using var last = await LoginGameAsync(saintHornChannel, newMId, newTicket);
        await AcknowledgeExitAsync(last);
        using var finalSwitch = await LoginGameAsync(advertisedGame, newMId, newTicket);
    }

    public async Task VerifyGameCmdRefusalAsync(ushort opcode, byte error, IReadOnlyList<int> bodyLengths)
    {
        using var client = await ConnectThroughAdvertisedRouteAsync(new(GameHost, AdvertisedGamePort));
        _ = await ReadGameFrameAsync(client.GetStream(), timeout.Token);
        foreach (var length in bodyLengths)
        {
            await client.GetStream().WriteAsync(EncodeGameClientFrame(1, opcode, new byte[length]), timeout.Token);
            var response = await ReadGameFrameAsync(client.GetStream(), timeout.Token);
            Assert.Equal((byte)1, response.Command);
            Assert.Equal(opcode, response.Type);
            Assert.Equal(new byte[] { 0, error }, response.Body);
        }
    }

    public async Task VerifyEmblemOperationRefusalsAsync()
    {
        using var client = await ConnectThroughAdvertisedRouteAsync(new(GameHost, AdvertisedGamePort));
        var stream = client.GetStream();
        _ = await ReadGameFrameAsync(stream, timeout.Token);
        await stream.WriteAsync(EncodeGameClientFrame(1, 0x0100, [1]), timeout.Token);
        var compound = await ReadGameFrameAsync(stream, timeout.Token);
        Assert.Equal(((byte)1, (ushort)0x0100), (compound.Command, compound.Type));
        Assert.Equal(new byte[] { 0, 0x16 }, compound.Body);

        await stream.WriteAsync(EncodeGameClientFrame(1, 0x03B8, new byte[25]), timeout.Token);
        var collect = await ReadGameFrameAsync(stream, timeout.Token);
        var reset = await ReadGameFrameAsync(stream, timeout.Token);
        Assert.Equal(((byte)1, (ushort)0x03B8), (collect.Command, collect.Type));
        Assert.Equal(((byte)1, (ushort)0x03B8), (reset.Command, reset.Type));
        Assert.Equal(new byte[] { 1, 1, 0, 0, 0, 0, 0, 0, 0 }, collect.Body);
        Assert.Equal(new byte[] { 1, 0, 0, 0, 0, 255, 255, 255, 255 }, reset.Body);
    }

    public async Task PrepareEquipmentLockSnapshotAsync(string snapshotPath)
    {
        const string loginId = "equipment-lock-player";
        const string password = "equipment lock fixture password";
        using var registration = await http.PostAsJsonAsync(GateProbe.Register, new { loginId, password }, timeout.Token);
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        var (mId, ticket) = await LoginEquipmentLockPlayerAsync();
        var endpoint = new AdvertisedEndpoint(GameHost, AdvertisedGamePort);
        using (var game = await LoginGameAsync(endpoint, mId, ticket))
        {
            var stream = game.GetStream();
            await stream.WriteAsync(EncodeGameClientFrame(1, 5, [0, .. EncodeDStrings("LockTester"), 0], sequence: 1), timeout.Token);
            Assert.Equal(new byte[] { 1 }, (await ReadUntilAsync(stream, 1, 5)).Body);
            await SeedLockEquipmentAsync();
            await stream.WriteAsync(EncodeGameClientFrame(1, 4, [0, 0], sequence: 2), timeout.Token);
            Assert.Equal(new byte[] { 0, 0 }, (await ReadUntilAsync(stream, 0, 0x00FB)).Body);
            await stream.WriteAsync(EncodeGameClientFrame(1, 0x010B, [0, 20, 0], sequence: 3), timeout.Token);
            Assert.Equal(new byte[] { 1, 0, 20, 0 }, (await ReadUntilAsync(stream, 1, 0x010B)).Body);
            await stream.WriteAsync(EncodeGameClientFrame(1, 0x010C, [0, 20, 0], sequence: 4), timeout.Token);
            Assert.Equal(Convert.FromHexString("0100140080F40300"), (await ReadUntilAsync(stream, 1, 0x010C)).Body);
            await AcknowledgeExitAsync(game);
        }

        await using var source = await OpenFixtureDatabaseAsync();
        await using var snapshot = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = snapshotPath,
            Pooling = false,
        }.ToString());
        await snapshot.OpenAsync(timeout.Token);
        source.BackupDatabase(snapshot);
    }

    public async Task VerifyEquipmentLockAfterRestartAsync()
    {
        var (mId, ticket) = await LoginEquipmentLockPlayerAsync();
        var endpoint = new AdvertisedEndpoint(GameHost, AdvertisedGamePort);
        using var reconnected = await LoginGameAsync(endpoint, mId, ticket);
        var next = reconnected.GetStream();
        await next.WriteAsync(EncodeGameClientFrame(1, 4, [0, 0], sequence: 1), timeout.Token);
        var snapshot = (await ReadUntilAsync(next, 0, 0x00FB)).Body;
        Assert.Equal(Convert.FromHexString("010000140002"), snapshot[..6]);
        Assert.InRange(BinaryPrimitives.ReadInt32LittleEndian(snapshot.AsSpan(6)), 259100, 259200);
        await next.WriteAsync(EncodeGameClientFrame(1, 0x010D, [0, 20, 0], sequence: 2), timeout.Token);
        Assert.Equal(new byte[] { 1, 0, 20, 0 }, (await ReadUntilAsync(next, 1, 0x010D)).Body);

        await next.WriteAsync(EncodeGameClientFrame(1, 0x010C, [0, 20, 0], sequence: 3), timeout.Token);
        Assert.Equal((byte)1, (await ReadUntilAsync(next, 1, 0x010C)).Body[0]);
        await using var database = await OpenFixtureDatabaseAsync();
        await using var advanceDeadline = database.CreateCommand();
        advanceDeadline.CommandText = "UPDATE items SET equipment_unlock_at_utc_ticks=1 WHERE item_uid=9001";
        Assert.Equal(1, await advanceDeadline.ExecuteNonQueryAsync(timeout.Token));
        Assert.Equal(new byte[] { 0, 20, 0 }, (await ReadUntilAsync(next, 0, 0x00FC)).Body);
        await next.WriteAsync(EncodeGameClientFrame(1, 0x010C, [0, 20, 0], sequence: 4), timeout.Token);
        Assert.Equal(new byte[] { 0, 0x13, 0, 0, 0, 0 }, (await ReadUntilAsync(next, 1, 0x010C)).Body);
    }

    private async Task<(string MId, string Ticket)> LoginEquipmentLockPlayerAsync()
    {
        const string loginId = "equipment-lock-player";
        const string password = "equipment lock fixture password";
        using var login = await http.PostAsJsonAsync(GateProbe.Login, new { loginId, password }, timeout.Token);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var document = JsonDocument.Parse(await login.Content.ReadAsStreamAsync(timeout.Token));
        return (document.RootElement.GetProperty("mId").GetString()!,
            document.RootElement.GetProperty("ticket").GetString()!);
    }

    private async Task<SqliteConnection> OpenFixtureDatabaseAsync()
    {
        var database = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(directory, "whole-route.db"),
            Pooling = false,
        }.ToString());
        await database.OpenAsync(timeout.Token);
        return database;
    }

    private async Task SeedLockEquipmentAsync()
    {
        await using var database = await OpenFixtureDatabaseAsync();
        await using var seed = database.CreateCommand();
        seed.CommandText = """
            INSERT INTO items(item_uid,item_core) VALUES(9001,@core);
            INSERT INTO item_slots(owner_scope,owner_id,list_type,slot_index,kind,id,core_uid,count)
            SELECT 'character',character_id,0,20,'world',9001,9001,1 FROM characters WHERE name='LockTester';
            """;
        var core = new byte[82];
        core[0] = 1; // Equipment kind, followed by the template and attribute seed.
        BinaryPrimitives.WriteInt32LittleEndian(core.AsSpan(1), 26596);
        BinaryPrimitives.WriteInt32LittleEndian(core.AsSpan(5), 1234);
        seed.Parameters.AddWithValue("@core", core);
        Assert.Equal(2, await seed.ExecuteNonQueryAsync(timeout.Token));
    }

    private async Task<GameFrame> ReadUntilAsync(NetworkStream stream, byte command, ushort type, int maximumFrames = 200)
    {
        for (var index = 0; index < maximumFrames; index++)
        {
            GameFrame frame;
            try { frame = await ReadGameFrameAsync(stream, timeout.Token); }
            catch (EndOfStreamException failure)
            {
                throw new InvalidDataException($"Host disconnected waiting for {command:X2}/{type:X4}.\n" + Snapshot(output), failure);
            }
            if (frame.Command == command && frame.Type == type) return frame;
            if (frame.Command == 1 && frame.Type == 4)
                Assert.Equal((byte)1, frame.Body[0]);
        }
        throw new InvalidDataException($"The fixture did not receive the expected frame {command:X2}/{type:X4}.");
    }

    private async Task AcknowledgeExitAsync(TcpClient client)
    {
        await client.GetStream().WriteAsync(EncodeGameClientFrame(0x01, 0x0003, [0]), timeout.Token);
        var response = await ReadGameFrameAsync(client.GetStream(), timeout.Token);
        Assert.Equal((byte)1, response.Command);
        Assert.Equal((ushort)0x0003, response.Type);
        Assert.Equal(new byte[] { 1 }, response.Body);
    }

    private async Task<TcpClient> LoginGameAsync(AdvertisedEndpoint endpoint, string mId, string ticket)
    {
        var client = await ConnectThroughAdvertisedRouteAsync(endpoint);
        try
        {
            _ = await ReadGameFrameAsync(client.GetStream(), timeout.Token);
            await client.GetStream().WriteAsync(EncodeGameClientFrame(0x01, 0x0001, EncodeDStrings(mId, ticket)), timeout.Token);
            var response = await ReadGameFrameAsync(client.GetStream(), timeout.Token);
            Assert.Equal((ushort)0x0001, response.Type);
            Assert.Equal((byte)1, response.Body[0]);
            for (var i = 0; i < 6; i++) _ = await ReadGameFrameAsync(client.GetStream(), timeout.Token);
            return client;
        }
        catch { client.Dispose(); throw; }
    }

    private async Task AssertLoginRejectedAsync(AdvertisedEndpoint endpoint, string mId, string ticket)
    {
        using var client = await ConnectThroughAdvertisedRouteAsync(endpoint);
        _ = await ReadGameFrameAsync(client.GetStream(), timeout.Token);
        await client.GetStream().WriteAsync(EncodeGameClientFrame(0x01, 0x0001, EncodeDStrings(mId, ticket)), timeout.Token);
        await Assert.ThrowsAsync<EndOfStreamException>(async () => await ReadGameFrameAsync(client.GetStream(), timeout.Token));
    }

    /// <summary>
    /// Opens one game connection through the advertised route (it reads the initial notice and stays
    /// open), then stops the Host with SIGTERM, which the Generic Host turns into StopAsync. Returns the
    /// exit code, or null when it did not exit in time, and the Host's output. Not available on Windows.
    /// </summary>
    public async Task<(int? ExitCode, string Output)> StopGracefullyWithAnOpenGameConnectionAsync(TimeSpan patience)
    {
        using var client = await this.ConnectThroughAdvertisedRouteAsync(new(GameHost, AdvertisedGamePort));
        var notice = await ReadGameFrameAsync(client.GetStream(), this.timeout.Token);
        Assert.Equal((ushort)0x0001, notice.Type);
        using (var kill = Process.Start("kill", ["-TERM", this.process.Id.ToString()]))
            await kill.WaitForExitAsync(this.timeout.Token);
        using var exit = new CancellationTokenSource(patience);
        try
        {
            await this.process.WaitForExitAsync(exit.Token);
        }
        catch (OperationCanceledException) when (exit.IsCancellationRequested)
        {
            return (null, Snapshot(this.output));
        }
        // The asynchronous output readers finish once the process has exited.
        this.process.WaitForExit();
        return (this.process.ExitCode, Snapshot(this.output));
    }

    public async ValueTask DisposeAsync()
    {
        this.timeout.Cancel();
        this.http.Dispose();
        this.timeout.Dispose();
        if (!this.process.HasExited)
        {
            this.process.Kill(entireProcessTree: true);
            await this.process.WaitForExitAsync();
        }

        this.process.Dispose();
        await TestDirectory.DeleteAsync(this.directory);
    }

    private async Task<TcpClient> ConnectThroughAdvertisedRouteAsync(
        AdvertisedEndpoint advertised)
    {
        Assert.True(
            this.routes.TryGetValue(advertised, out var local),
            $"No test route exists for advertised endpoint {advertised.Host}:{advertised.Port}.");
        var client = new TcpClient();
        try
        {
            await client.ConnectAsync(local!.Address, local.Port, this.timeout.Token);
            return client;
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    /// <summary>The whole route starts with a launcher login, so the gate is ready once login is (HTTP and game).</summary>
    private Task WaitForGateAsync() => GateProbe.WaitUntilServedAsync(
        this.http,
        GateProbe.Login,
        () => this.process.HasExited
            ? $"Host exited with code {this.process.ExitCode}.{Environment.NewLine}{Snapshot(this.output)}"
            : null,
        this.timeout.Token);

    private static Process StartHost(
        string directory,
        int httpPort,
        int channelListenerPort,
        int gameListenerPort,
        int secondGameListenerPort,
        int saintHornListenerPort,
        string gateToken,
        StringBuilder output,
        IReadOnlyDictionary<string, string>? configuration)
    {
        var startInfo = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = directory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        startInfo.ArgumentList.Add(typeof(Program).Assembly.Location);
        if (configuration is not null)
            foreach (var (key, value) in configuration)
                startInfo.Environment[key] = value;
        startInfo.Environment["LauncherAuth__Enabled"] = "true";
        startInfo.Environment["LauncherAuth__ListenUrl"] = $"http://127.0.0.1:{httpPort}";
        startInfo.Environment["LauncherAuth__PublicChannel__Host"] = ChannelHost;
        startInfo.Environment["LauncherAuth__PublicChannel__Port"] = AdvertisedChannelPort.ToString();
        startInfo.Environment["Channel__UseScriptCatalog"] = "false";
        startInfo.Environment["Networking__Enabled"] = "true";
        startInfo.Environment["Networking__UdpDiscoveryEnabled"] = "false";
        startInfo.Environment["Networking__ChannelPort"] = channelListenerPort.ToString();
        startInfo.Environment["Networking__GamePorts__0"] = gameListenerPort.ToString();
        startInfo.Environment["Networking__GamePorts__1"] = secondGameListenerPort.ToString();
        startInfo.Environment["Networking__GamePorts__2"] = saintHornListenerPort.ToString();
        startInfo.Environment["Channel__PublicServerIp"] = GameHost;
        startInfo.Environment["Channel__Channels__0__Host"] = GameHost;
        startInfo.Environment["Channel__Channels__0__Port"] = AdvertisedGamePort.ToString();
        startInfo.Environment["Channel__Channels__1__Host"] = GameHost;
        startInfo.Environment["Channel__Channels__1__Port"] = (AdvertisedGamePort + 1).ToString();
        startInfo.Environment["Channel__Channels__2__Host"] = GameHost;
        startInfo.Environment["Channel__Channels__2__Port"] = (AdvertisedGamePort + 2).ToString();
        startInfo.Environment["Game__EndpointHost"] = FollowUpHost;
        startInfo.Environment["GameLogin__ConnectionPort"] = FollowUpConnectionPort.ToString();
        startInfo.Environment["GameLogin__EndpointPortA"] = FollowUpPortA.ToString();
        startInfo.Environment["GameLogin__EndpointPortB"] = FollowUpPortB.ToString();
        startInfo.Environment["Database__Path"] = Path.Combine(directory, "whole-route.db");
        // Set explicitly, never on the command line, so the test process's own variable cannot leak in.
        startInfo.Environment["LauncherAuth__GateToken"] = gateToken;

        var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("The Host process could not be started.");
        process.OutputDataReceived += (_, args) => Append(output, args.Data);
        process.ErrorDataReceived += (_, args) => Append(output, args.Data);
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return process;
    }

    private static AdvertisedEndpoint ReadEndpoint(JsonElement endpoint) => new(
        endpoint.GetProperty("host").GetString()!,
        endpoint.GetProperty("port").GetInt32());

    private static async Task SendChannelRequestAsync(
        NetworkStream stream,
        byte messageNumber,
        CancellationToken cancellationToken)
    {
        var frame = new byte[11];
        frame[0] = 0x7C;
        frame[1] = messageNumber;
        BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(2, 4), (uint)frame.Length);
        frame[10] = 1;
        await stream.WriteAsync(frame, cancellationToken);
    }

    private static async Task<(byte MessageNumber, byte[] Body)> ReadChannelFrameAsync(
        NetworkStream stream,
        CancellationToken cancellationToken)
    {
        var header = new byte[11];
        await stream.ReadExactlyAsync(header, cancellationToken);
        var totalLength = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(2, 4));
        var body = new byte[checked((int)totalLength - header.Length)];
        await stream.ReadExactlyAsync(body, cancellationToken);
        return (header[1], body);
    }

    private static byte[] DecryptChannelPayload(byte[] body, string key)
    {
        using var input = new MemoryStream(body);
        using var zlib = new ZLibStream(input, CompressionMode.Decompress);
        using var encrypted = new MemoryStream();
        zlib.CopyTo(encrypted);
        using var aes = Aes.Create();
        aes.Key = Encoding.ASCII.GetBytes(key.PadRight(16, '\0'));
        return aes.DecryptEcb(encrypted.ToArray(), PaddingMode.None);
    }

    private static string ReadFixedAscii(ReadOnlySpan<byte> bytes)
    {
        var terminator = bytes.IndexOf((byte)0);
        return Encoding.ASCII.GetString(terminator < 0 ? bytes : bytes[..terminator]);
    }

    private static byte[] EncodeGameClientFrame(
        byte command,
        ushort type,
        ReadOnlySpan<byte> body, ushort sequence = 0)
    {
        const int headerLength = 14;
        var frame = new byte[headerLength + body.Length];
        frame[0] = command;
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(1, 2), type);
        BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(3, 4), (uint)frame.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(12, 2), sequence);
        body.CopyTo(frame.AsSpan(headerLength));
        return frame;
    }

    private static byte[] EncodeDStrings(params string[] values)
    {
        using var stream = new MemoryStream();
        Span<byte> length = stackalloc byte[4];
        foreach (var value in values)
        {
            var bytes = Encoding.ASCII.GetBytes(value);
            BinaryPrimitives.WriteInt32LittleEndian(length, bytes.Length);
            stream.Write(length);
            stream.Write(bytes);
        }

        return stream.ToArray();
    }

    private async Task<GameFrame> ReadGameFrameAsync(
        NetworkStream stream,
        CancellationToken cancellationToken)
    {
        try
        {
            const int headerLength = 15;
            var header = new byte[headerLength];
            await stream.ReadExactlyAsync(header, cancellationToken);
            var totalLength = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(3, 4));
            var body = new byte[totalLength - headerLength];
            await stream.ReadExactlyAsync(body, cancellationToken);
            return new GameFrame(
                header[0],
                BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(1, 2)),
                body);
        }
        catch (OperationCanceledException) when (this.timeout.IsCancellationRequested)
        {
            throw new Xunit.Sdk.XunitException(
                "Timed out reading a Game frame. Host output:" + Environment.NewLine
                + Snapshot(this.output));
        }
    }

    private static IReadOnlyList<int> GetAvailablePorts(int count)
    {
        var ports = new List<int>(count);
        while (ports.Count < count)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            if (!ports.Contains(port))
            {
                ports.Add(port);
            }
        }

        return ports;
    }

    private static void Append(StringBuilder output, string? line)
    {
        if (line is null) return;
        Dfo.Server.Testing.GameplayAssertionRecorder.ObserveHostOutput(line);
        lock (output) output.AppendLine(line);
    }

    private static string Snapshot(StringBuilder output)
    {
        lock (output) return output.ToString();
    }

    private readonly record struct AdvertisedEndpoint(string Host, int Port);
    private readonly record struct GameFrame(byte Command, ushort Type, byte[] Body);
}
