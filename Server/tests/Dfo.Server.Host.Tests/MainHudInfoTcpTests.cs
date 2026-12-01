using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using Dfo.Server.Testing;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Host.Tests;

public sealed class MainHudInfoTcpTests
{
    [PvfFact]
    public async Task Save_replays_full_body_after_restart_on_the_same_account_only()
    {
        var snapshot = Path.Combine(Path.GetTempPath(), $"main-hud-{Guid.NewGuid():N}.db");
        try
        {
            await using (var writer = await EndToEndHostHarness.StartAsync())
                await writer.PrepareMainHudSnapshotAsync(snapshot);

            await using var reader = await EndToEndHostHarness.StartAsync(snapshot);
            await reader.VerifyMainHudAfterRestartAsync();
        }
        finally
        {
            File.Delete(snapshot);
        }
    }
}

internal sealed partial class EndToEndHostHarness
{
    private const ushort MainHudOpcode = 0x034E;
    private const string MainHudOwner = "main-hud-owner";
    private const string MainHudOther = "main-hud-other";
    private const string MainHudFixturePassword = "main hud fixture password";

    public async Task PrepareMainHudSnapshotAsync(string snapshotPath)
    {
        foreach (var loginId in new[] { MainHudOwner, MainHudOther })
        {
            using var registration = await http.PostAsJsonAsync(GateProbe.Register,
                new { loginId, password = MainHudFixturePassword }, timeout.Token);
            Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        }

        using (var game = await LoginMainHudPlayerAsync(MainHudOwner))
        {
            var stream = game.GetStream();
            await stream.WriteAsync(EncodeGameClientFrame(1, 5, [0, .. EncodeDStrings("HudFirst"), 0], sequence: 1), timeout.Token);
            Assert.Equal(new byte[] { 1 }, (await ReadUntilAsync(stream, 1, 5)).Body);
            await stream.WriteAsync(EncodeGameClientFrame(1, 5, [0, .. EncodeDStrings("HudSecond"), 0], sequence: 2), timeout.Token);
            Assert.Equal(new byte[] { 1 }, (await ReadUntilAsync(stream, 1, 5)).Body);
            await stream.WriteAsync(EncodeGameClientFrame(1, 4, [0, 0], sequence: 3), timeout.Token);
            Assert.Equal(1, (await ReadUntilAsync(stream, 1, 4)).Body[0]);
            _ = await ReadUntilAsync(stream, 0, 0x00FB, maximumFrames: 1024);

            await stream.WriteAsync(EncodeGameClientFrame(1, MainHudOpcode, MainHudPayload(14), sequence: 4), timeout.Token);
            byte[] firstReply = [1, .. MainHudPayload(14)];
            Assert.Equal(firstReply, (await ReadUntilAsync(stream, 1, MainHudOpcode, maximumFrames: 1024)).Body);

            var latest = MainHudPayload(26);
            await stream.WriteAsync(EncodeGameClientFrame(1, MainHudOpcode, latest, sequence: 5), timeout.Token);
            byte[] latestReply = [1, .. latest];
            Assert.Equal(latestReply, (await ReadUntilAsync(stream, 1, MainHudOpcode)).Body);

            await stream.WriteAsync(EncodeGameClientFrame(1, MainHudOpcode, MainHudPayload(14), sequence: 5), timeout.Token);
            await stream.WriteAsync(EncodeGameClientFrame(1, MainHudOpcode, latest[..^1], sequence: 6), timeout.Token);
            Assert.Equal(new byte[] { 0, 4 }, (await ReadUntilAsync(stream, 1, MainHudOpcode)).Body);
        }

        await using var source = await OpenFixtureDatabaseAsync();
        await using var snapshot = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = snapshotPath, Pooling = false }.ToString());
        await snapshot.OpenAsync(timeout.Token);
        source.BackupDatabase(snapshot);
    }

    public async Task VerifyMainHudAfterRestartAsync()
    {
        using (var owner = await LoginMainHudPlayerAsync(MainHudOwner))
        {
            var ownerStream = owner.GetStream();
            var replay = await ReadGameFrameAsync(ownerStream, timeout.Token);
            Assert.Equal(((byte)1, MainHudOpcode), (replay.Command, replay.Type));
            byte[] expected = [1, .. MainHudPayload(26)];
            Assert.Equal(expected, replay.Body);
            await ownerStream.WriteAsync(EncodeGameClientFrame(1, 4, [1, 0], sequence: 1), timeout.Token);
            Assert.Equal(1, (await ReadUntilAsync(ownerStream, 1, 4)).Body[0]);
        }

        using var other = await LoginMainHudPlayerAsync(MainHudOther);
        var stream = other.GetStream();
        await stream.WriteAsync(EncodeGameClientFrame(1, 8, [0xFF, 0xFF, 2], sequence: 1), timeout.Token);
        var roster = await ReadGameFrameAsync(stream, timeout.Token);
        Assert.Equal(((byte)0, (ushort)2), (roster.Command, roster.Type));
    }

    private async Task<TcpClient> LoginMainHudPlayerAsync(string loginId)
    {
        using var login = await http.PostAsJsonAsync(GateProbe.Login,
            new { loginId, password = MainHudFixturePassword }, timeout.Token);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var document = JsonDocument.Parse(await login.Content.ReadAsStreamAsync(timeout.Token));
        return await LoginGameAsync(new(GameHost, AdvertisedGamePort), document.RootElement.GetProperty("mId").GetString()!,
            document.RootElement.GetProperty("ticket").GetString()!);
    }

    private static byte[] MainHudPayload(byte hiddenSlot)
    {
        var body = new byte[164];
        body[hiddenSlot * 4] = hiddenSlot;
        body[hiddenSlot * 4 + 2] = 1;
        return body;
    }
}
