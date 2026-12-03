using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Dfo.Server.Testing;

namespace Dfo.Server.Host.Tests;

public sealed class OnlineTimeRewardTcpTests
{
    [PvfFact]
    public async Task Packaged_host_pays_two_world_periods_and_sends_the_wallet_before_the_notice()
    {
        await using var harness = await EndToEndHostHarness.StartAsync(patience: TimeSpan.FromMinutes(4),
            configuration: new Dictionary<string, string>
            {
                ["Networking__TcpBindAddress"] = "127.0.0.1",
                ["OnlineTimeReward__Enabled"] = "true",
                ["OnlineTimeReward__IntervalMinutes"] = "1",
                ["OnlineTimeReward__Cera"] = "10",
                ["OnlineTimeReward__TokenCera"] = "30",
                ["OnlineTimeReward__Notice"] = "true",
            });

        await harness.VerifyOnlineTimeRewardAsync();
    }
}

internal sealed partial class EndToEndHostHarness
{
    public async Task VerifyOnlineTimeRewardAsync()
    {
        const string playerLogin = "online-reward-player";
        const string rosterLogin = "online-reward-roster";
        using var roster = await RegisterOnlineRewardPlayerAsync(rosterLogin);
        using var player = await RegisterOnlineRewardPlayerAsync(playerLogin);
        Assert.Equal((0, 0), await ReadOnlineRewardBalancesAsync(rosterLogin));
        Assert.Equal((0, 0), await ReadOnlineRewardBalancesAsync(playerLogin));
        var stream = player.GetStream();
        await stream.WriteAsync(EncodeGameClientFrame(1, 5, [0, .. EncodeDStrings("WorldReward"), 0], sequence: 1), timeout.Token);
        Assert.Equal(new byte[] { 1 }, (await ReadUntilAsync(stream, 1, 5)).Body);

        var onlineTime = Stopwatch.StartNew();
        await stream.WriteAsync(EncodeGameClientFrame(1, 4, [0, 0], sequence: 2), timeout.Token);
        Assert.Equal(1, (await ReadUntilAsync(stream, 1, 4)).Body[0]);
        AssertOnlineRewardWallet(await ReadUntilAsync(stream, 0, 0x0035, maximumFrames: 1024), 0, 0);
        _ = await ReadUntilAsync(stream, 0, 0x00FB, maximumFrames: 1024);

        for (var cycle = 1; cycle <= 2; cycle++)
        {
            var wallet = await ReadOnlineRewardFrameAsync(stream);
            Assert.Equal(0x0035, wallet.Type);
            AssertOnlineRewardWallet(wallet, 10 * cycle, 30 * cycle);
            Assert.True(onlineTime.Elapsed >= TimeSpan.FromMinutes(cycle), $"Reward {cycle} arrived early.");

            var notice = await ReadOnlineRewardFrameAsync(stream);
            Assert.Equal(0x01F7, notice.Type);
            Assert.Equal(0, notice.Body[0]);
            Assert.Equal(notice.Body.Length - 5, BinaryPrimitives.ReadInt32LittleEndian(notice.Body.AsSpan(1)));
            Assert.Equal("在线奖励：获得 10 点券、30 代币。", Encoding.UTF8.GetString(notice.Body.AsSpan(5)));
        }

        Assert.Equal((20, 60), await ReadOnlineRewardBalancesAsync(playerLogin));
        Assert.Equal((0, 0), await ReadOnlineRewardBalancesAsync(rosterLogin));
    }

    private async Task<TcpClient> RegisterOnlineRewardPlayerAsync(string loginId)
    {
        var input = new { loginId, password = "isolated online reward fixture" };
        using var registration = await http.PostAsJsonAsync(GateProbe.Register, input, timeout.Token);
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        using var login = await http.PostAsJsonAsync(GateProbe.Login, input, timeout.Token);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var document = JsonDocument.Parse(await login.Content.ReadAsStreamAsync(timeout.Token));
        var root = document.RootElement;
        return await LoginGameAsync(new(GameHost, AdvertisedGamePort), root.GetProperty("mId").GetString()!,
            root.GetProperty("ticket").GetString()!);
    }

    private async Task<(int Cera, int TokenCera)> ReadOnlineRewardBalancesAsync(string loginId)
    {
        await using var database = await OpenFixtureDatabaseAsync();
        await using var balances = database.CreateCommand();
        balances.CommandText = "SELECT cera,token_cera FROM accounts WHERE m_id=@login";
        balances.Parameters.AddWithValue("@login", loginId);
        await using var reader = await balances.ExecuteReaderAsync(timeout.Token);
        Assert.True(await reader.ReadAsync(timeout.Token));
        return (reader.GetInt32(0), reader.GetInt32(1));
    }

    private async Task<GameFrame> ReadOnlineRewardFrameAsync(NetworkStream stream)
    {
        while (true)
        {
            var frame = await ReadGameFrameAsync(stream, timeout.Token);
            if (frame.Command == 0 && frame.Type is 0x0035 or 0x01F7)
                return frame;
        }
    }

    private static void AssertOnlineRewardWallet(GameFrame frame, int cera, int tokenCera)
    {
        Assert.Equal(13, frame.Body.Length);
        Assert.Equal(1, frame.Body[0]);
        Assert.Equal(cera, BinaryPrimitives.ReadInt32LittleEndian(frame.Body.AsSpan(1)));
        Assert.Equal(tokenCera, BinaryPrimitives.ReadInt32LittleEndian(frame.Body.AsSpan(5)));
        Assert.Equal(0, BinaryPrimitives.ReadInt32LittleEndian(frame.Body.AsSpan(9)));
    }
}
