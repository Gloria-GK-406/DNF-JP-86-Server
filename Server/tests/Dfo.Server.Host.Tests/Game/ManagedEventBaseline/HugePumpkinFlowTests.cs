using System.Buffers.Binary;
using System.Text;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Mail;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Scheduling;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Mail;
using Dfo.Server.Data.Networking;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

[Trait("Category", "Unit")]
public sealed class HugePumpkinFlowTests
{
    private const ushort Query = 0x0498;
    private const ushort Hit = 0x0499;
    private const int Axe = 10006460;
    private const int Fragment = 10006464;
    private const int Candy = 10006461;

    [Fact]
    public async Task A_confirmed_hit_grants_the_previous_days_tier_until_the_following_reset()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync();
        await server.SeedPlayerAsync();
        await server.ConnectPumpkinPlayerAsync();
        var reset = server.NextPumpkinReset();
        server.Now = reset.AddMinutes(-5);
        using var configure = await server.ChangeAsGmAsync(new(2289, 0, "configure", "南瓜", "南瓜",
            "", "", "", reset.AddHours(-1), reset.AddDays(2)));
        Assert.True(configure.IsSuccessStatusCode, await configure.Content.ReadAsStringAsync());
        await server.DrainConfigurationRefreshAsync();
        using var enable = await server.ChangeAsGmAsync(new(2289, 1, "enable"));
        Assert.True(enable.IsSuccessStatusCode, await enable.Content.ReadAsStringAsync());
        await server.DrainConfigurationRefreshAsync();

        for (var i = 0; i < 2; i++)
        {
            await server.SettlePumpkinClearAsync();
            Assert.Equal(1, Cmd(await server.DispatchPumpkinAsync(Hit, new byte[18]), Hit)[0]);
        }
        Assert.Equal(new[] { "2" }, await server.PumpkinSqlAsync("SELECT remaining_hp FROM event_huge_pumpkin_daily_hits;"));
        Assert.Empty(Buffs(await server.RefreshPumpkinDayAsync(), 0x01E8));
        Assert.DoesNotContain(await server.EntryAsync(), line => line.Contains(" 0:01E8 ", StringComparison.Ordinal));

        server.Now = reset;
        var online = Assert.Single(Buffs(await server.RefreshPumpkinDayAsync(), 0x01E8));
        Assert.Equal(1095, BinaryPrimitives.ReadInt32LittleEndian(online.AsSpan(16)));
        Assert.Equal(1, BinaryPrimitives.ReadInt32LittleEndian(online.AsSpan(20)));
        Assert.Contains(await server.EntryAsync(), line => line.Contains(" 0:01E8 ", StringComparison.Ordinal));
        await server.ConnectPlayerAsync(account: 2);
        Assert.Empty(Buffs(await server.RefreshPumpkinDayAsync(), 0x01E8));

        await server.ConnectPumpkinPlayerAsync();
        server.Now = reset.AddDays(1).AddTicks(-1);
        Assert.Single(Buffs(await server.RefreshPumpkinDayAsync(), 0x01E8));
        server.Now = reset.AddDays(1);
        var expired = await server.RefreshPumpkinDayAsync();
        Assert.Empty(Buffs(expired, 0x01E8));
        Assert.Contains(Buffs(expired, 0x01E9), frame => BinaryPrimitives.ReadInt32LittleEndian(frame.AsSpan(16)) == 1095);
        Assert.DoesNotContain(await server.EntryAsync(), line => line.Contains(" 0:01E8 ", StringComparison.Ordinal));
    }

    private static IEnumerable<byte[]> Buffs(IReadOnlyList<byte[]> frames, ushort type) => frames.Where(frame =>
        frame[0] == 0 && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == type);

    [Fact]
    public async Task Real_dispatch_and_database_complete_the_pumpkin_round_and_exchange()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync();
        await server.SeedPlayerAsync();
        await server.ConnectPumpkinPlayerAsync();
        Assert.Equal(new byte[] { 0, 0 }, Cmd(await server.DispatchPumpkinAsync(Query, []), Query));
        await server.SettlePumpkinClearAsync();
        Assert.Equal(0, await server.PumpkinHoldingAsync(Axe));

        await Change(Configure(0, "configure"));
        await Change(new(2289, 1, "enable"));
        Assert.Equal(new byte[] { 1, 0, 0, 0, 0, 4, 0, 0, 0, 4, 0, 0, 0 },
            Cmd(await server.DispatchPumpkinAsync(Query, []), Query));
        Assert.Contains("HP 4/4", Notice(await server.PumpkinChatAsync("!pumpkin")));
        Assert.Equal(new byte[] { 0, 0 }, Cmd(await server.DispatchPumpkinAsync(Hit, new byte[18]), Hit));
        Assert.Contains("需要携带", Notice(await server.PumpkinChatAsync("!pumpkin hit")));
        Assert.Contains("需要携带", Notice(await server.PumpkinChatAsync("!pumpkin trade")));

        await server.SettlePumpkinClearAsync(basisLevel: 60);
        Assert.Equal(0, await server.PumpkinHoldingAsync(Axe));
        for (var i = 1; i <= 4; i++)
        {
            var frames = await server.SettlePumpkinClearAsync();
            Assert.Contains("魔法斧子", Notice(frames));
            Assert.Equal(i, await server.PumpkinHoldingAsync(Axe));
        }

        var hit = await server.DispatchPumpkinAsync(Hit, new byte[18]);
        Assert.Equal(new byte[] { 1, 0, 0, 0, 0, 3, 0, 0, 0, 0, 0, 0, 0 }, Cmd(hit, Hit));
        var axeSlot = AssertAxeDeltaBeforeHit(hit, Axe, 3);
        Assert.Equal(3, await server.PumpkinHoldingAsync(Axe));
        Assert.Equal(1, await server.PumpkinHoldingAsync(Fragment));
        Assert.Empty(await server.DispatchPumpkinAsync(Hit, new byte[18], fresh: false));
        Assert.Equal(3, await server.PumpkinHoldingAsync(Axe));
        Assert.Equal(1, await server.PumpkinHoldingAsync(Fragment));
        Assert.Empty(await server.DispatchPumpkinAsync(Hit, new byte[17], validBody: false));

        await server.PumpkinExecuteAsync("""
            CREATE TRIGGER reject_pumpkin_phase BEFORE UPDATE ON event_huge_pumpkin
            WHEN NEW.remaining_hp=2 BEGIN SELECT RAISE(ABORT,'pumpkin-test rollback'); END;
            """);
        var failed = await Record.ExceptionAsync(() => server.PumpkinChatAsync("!pumpkin hit"));
        Assert.Contains("pumpkin-test rollback", Assert.IsType<Microsoft.Data.Sqlite.SqliteException>(failed).Message);
        Assert.Equal(3, await server.PumpkinHoldingAsync(Axe));
        Assert.Equal(1, await server.PumpkinHoldingAsync(Fragment));
        Assert.Empty(await server.PumpkinCandyMailAsync());
        Assert.Equal(new[] { "3" }, await server.PumpkinSqlAsync("SELECT remaining_hp FROM event_huge_pumpkin;"));
        await server.PumpkinExecuteAsync("DROP TRIGGER reject_pumpkin_phase;");
        Assert.Contains("阶段奖励", Notice(await server.PumpkinChatAsync("!pumpkin hit")));
        Assert.Equal(new[] { 1 }, await server.PumpkinCandyMailAsync());
        await server.ConnectPlayerAsync(account: 2);
        Assert.Contains("HP 2/4", Notice(await server.PumpkinChatAsync("!pumpkin")));
        Assert.Empty(await server.PumpkinCandyMailAsync());
        await server.ConnectPumpkinPlayerAsync();
        Assert.Contains("HP 2/4", Notice(await server.PumpkinChatAsync("!pumpkin")));
        Assert.Contains("HP 1/4", Notice(await server.PumpkinChatAsync("!pumpkin hit")));
        var finalHit = await server.DispatchPumpkinAsync(Hit, new byte[18]);
        Assert.Equal(new byte[] { 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, Cmd(finalHit, Hit));
        Assert.Contains("HP 0/4", Notice(finalHit));
        Assert.Equal(axeSlot, AssertAxeDeltaBeforeHit(finalHit, -1, 0));
        Assert.Equal(new[] { 1, 2 }, await server.PumpkinCandyMailAsync());
        Assert.Contains("已击破", Notice(await server.PumpkinChatAsync("!pumpkin hit")));
        Assert.Equal(new[] { "0" }, await server.PumpkinSqlAsync("SELECT remaining_hp FROM event_huge_pumpkin;"));
        Assert.Equal(0, await server.PumpkinHoldingAsync(Axe));
        Assert.Equal(4, await server.PumpkinHoldingAsync(Fragment));
        Assert.Contains("兑换", Notice(await server.PumpkinChatAsync("!pumpkin trade")));
        Assert.Empty(await server.PumpkinChatAsync("!pumpkin trade", fresh: false));
        Assert.Equal(3, await server.PumpkinHoldingAsync(Fragment));
        Assert.Equal(1, await server.PumpkinHoldingAsync(Candy));
        Assert.Equal(new[] { 1, 2 }, await server.PumpkinCandyMailAsync());
        await server.SettlePumpkinClearAsync();
        Assert.Equal(0, await server.PumpkinHoldingAsync(Axe));
        Assert.Equal(new[] { "4" }, await server.PumpkinSqlAsync("SELECT count(*) FROM event_consumed_runs WHERE event_id=2289;"));

        await Change(new(2289, 2, "disable"));
        Assert.Equal(new byte[] { 0, 0 }, Cmd(await server.DispatchPumpkinAsync(Query, []), Query));
        await Change(Configure(3, "new-season"));
        await Change(new(2289, 4, "enable"));
        Assert.Contains("HP 4/4", Notice(await server.PumpkinChatAsync("!pumpkin")));

        EventChange Configure(long revision, string action) => new(2289, revision, action, "巨型南瓜", "南瓜",
            "", "", "", server.Now.AddHours(-1), server.Now.AddHours(1));

        async Task Change(EventChange change)
        {
            using var response = await server.ChangeAsGmAsync(change);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            await server.DrainConfigurationRefreshAsync();
        }
    }

    private static short AssertAxeDeltaBeforeHit(IReadOnlyList<byte[]> frames, int itemId, int expectedCount)
    {
        var beforeHit = frames.TakeWhile(frame =>
            frame[0] != 1 || BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) != Hit);
        var delta = Assert.Single(beforeHit, frame => frame[0] == 0
            && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == 0x000E
            && BinaryPrimitives.ReadInt32LittleEndian(frame.AsSpan(20)) == itemId);
        Assert.Equal(1, BinaryPrimitives.ReadUInt16LittleEndian(delta.AsSpan(16)));
        Assert.Equal(expectedCount, BinaryPrimitives.ReadInt32LittleEndian(delta.AsSpan(24)));
        return BinaryPrimitives.ReadInt16LittleEndian(delta.AsSpan(18));
    }

    private static byte[] Cmd(IReadOnlyList<byte[]> frames, ushort type) =>
        Assert.Single(frames, x => x[0] == 1 && BinaryPrimitives.ReadUInt16LittleEndian(x.AsSpan(1)) == type)[15..];

    private static string Notice(IReadOnlyList<byte[]> frames)
    {
        var f = Assert.Single(frames, x => x[0] == 0 && BinaryPrimitives.ReadUInt16LittleEndian(x.AsSpan(1)) == 0x01F7);
        Assert.Equal(2, f[15]);
        return Encoding.UTF8.GetString(f.AsSpan(20));
    }
}

internal sealed partial class ManagedEventBaselineHost
{
    private long pumpkinOrdinal;

    internal async Task ConnectPumpkinPlayerAsync()
    {
        await ConnectPlayerAsync();
        var snapshot = await ReadEntryAsync(TownPort, withoutSnapshot: true);
        await WriteAsync(() => Get<ISelectCharacterEntryInventoryDomainService>().PrepareLeaseAsync(Session, snapshot, default));
    }

    internal Task<List<string>> PumpkinSqlAsync(string sql) => host.ReadAsync(sql);
    internal Task PumpkinExecuteAsync(string sql) => host.ExecuteAsync(sql);

    internal DateTimeOffset NextPumpkinReset() => Get<IDailyResetRuleService>().PeriodStart(Now).AddDays(1);

    internal async Task<IReadOnlyList<byte[]>> RefreshPumpkinDayAsync()
    {
        outbound.Clear();
        const string id = "huge-pumpkin.daily-refresh";
        var state = new ScheduledTaskRunState { Requested = Now };
        await Get<ICommandBus>().SendInternalAsync(new ScheduledGameplayTaskCommand(id, state, 1),
            new(GameplayCallSource.Timer, GameplayCallChain.NewRoot(GameplayCallSource.Timer),
                $"timer:ScheduledTaskHostedService/{id}", InternalCommandCancellation.BodyOnly), default);
        return SelectedFrames;
    }

    internal async Task<int> PumpkinHoldingAsync(int itemId) => await TestGameplay.RunAsync(Services, async () =>
        (await Get<ICharacterBusinessInventoryDomainService>().FindCarriedItemsAsync(Session.CharacterId, itemId, default))?.Sum(x => x.Count) ?? 0);

    internal async Task<int[]> PumpkinCandyMailAsync() => await TestGameplay.RunAsync(Services, async () =>
        (await Get<IMailboxQueryDomainService>().InboxAsync(Session.CharacterId))
            .SelectMany(x => x.Attachments).Select(x => x.Asset).OfType<MailAsset.Stackable>()
            .Where(x => x.ItemId == 10006461).Select(x => x.Count).Order().ToArray());

    internal Task<IReadOnlyList<byte[]>> PumpkinChatAsync(string line, bool fresh = true)
    {
        var text = Encoding.UTF8.GetBytes(line);
        var body = new byte[11 + text.Length];
        body[0] = 3;
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(7), text.Length);
        text.CopyTo(body, 11);
        return DispatchPumpkinAsync(0x0011, body, fresh);
    }

    internal async Task<IReadOnlyList<byte[]>> SettlePumpkinClearAsync(byte basisLevel = 86)
    {
        var run = await PrepareSettlingRunAsync(basisLevel);
        var body = new byte[11];
        body[10] = 80;
        var frames = await DispatchPumpkinAsync(0x002E, body);
        Assert.Contains(frames, frame => frame[0] == 0 && Opcode(frame) == 0x0022);
        await DispatchPumpkinAsync(0x002E, body);
        await WriteAsync(() => Get<IDungeonRunDepartureDomainService>().EndRunAsync(run.RunId));
        return frames;
    }

    internal async Task<IReadOnlyList<byte[]>> DispatchPumpkinAsync(ushort type, byte[] body, bool fresh = true, bool validBody = true)
    {
        outbound.Clear();
        var registration = Assert.Single(Services.GetServices<GameMessageDecoderRegistration>(),
            x => x.Selector == 1 && x.Type == type);
        var decoder = Assert.IsAssignableFrom<IGameMessageDecoder>(Services.GetRequiredService(registration.DecoderType));
        var ordinal = ++pumpkinOrdinal;
        var metadata = new GameMessageMetadata(1, type, 0, (ushort)(fresh ? ordinal : ordinal - 1))
        {
            InboundOrdinal = ordinal,
            SequenceIsFresh = fresh,
        };
        if (!validBody)
        {
            Assert.Throws<InvalidDataException>(() => decoder.Decode(metadata, body));
            return [];
        }
        var message = decoder.Decode(metadata.WithRawBody(body), body);
        Assert.NotNull(message);
        await Get<INetworkMessageDispatcher>().DispatchAsync(new(Connection), message, default);
        return SelectedFrames;
    }
}
