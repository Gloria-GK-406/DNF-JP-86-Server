using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.LuckyPick;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

public sealed class LuckyPickFlowTests
{
    private const int EventId = 129;
    private const ushort Board = 0x0254;
    private const ushort Draw = 0x0255;
    private const ushort Chance = 0x0256;
    private static readonly LuckyPickRules Rules = new(3, 4, [new(3033, 8, 9), new(3034, 2, 1)]);

    [Theory]
    [Trait("Category", "Unit")]
    [InlineData(0, 3030)]
    [InlineData(69, 3030)]
    [InlineData(70, 3032)]
    [InlineData(89, 3032)]
    [InlineData(90, 3031)]
    [InlineData(99, 3031)]
    public void Default_weights_have_exact_bucket_edges(int roll, int item)
    {
        var random = new FixedRoll(roll);
        var (prize, missesAfter) = LuckyPickRules.Defaults().Draw(2, random);
        Assert.Equal(item, prize.ItemId);
        Assert.Equal(item == 3031 ? 0 : 3, missesAfter);
        Assert.Equal(1, random.Calls);
        var guaranteed = LuckyPickRules.Defaults().Draw(3, random);
        Assert.Equal(3031, guaranteed.Prize.ItemId);
        Assert.Equal(0, guaranteed.MissesAfter);
        Assert.Equal(1, random.Calls);
    }

    [Fact]
    public async Task Legacy_frozen_season_keeps_fixed_chances_and_its_own_prizes()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync(configureServices: services =>
        {
            ManagedEventBaselineHost.RegisterIsolatedSelection(services);
            services.AddSingleton(Rules with { EarnedChances = true });
            services.AddSingleton<ILotteryRandomSource>(new FixedRoll(0));
        });
        await server.SeedPlayerAsync();
        await EnableAsync(server, server.Now);
        await server.ExecutePickSqlAsync("""
            UPDATE event_configuration
            SET state = '{"DailyDraws":2,"GuaranteedDraw":4,"Prizes":[{"ItemId":3034,"Count":2,"Weight":1},{"ItemId":3033,"Count":8,"Weight":9}]}'
            WHERE event_id = 129;
            """);

        await server.SelectCharacterAsync();
        AssertBoard(Assert.Single(server.SelectedFrames, frame => Is(frame, Board)), 2);
        AssertDraw(Assert.Single(await server.SendPickAsync(Draw, [1, 0])), 1, 1, 3034);
        Assert.Equal(["3034:2"], await server.PickMailAsync(1));
    }

    [Fact]
    public async Task Native_board_awards_once_per_cell_keeps_account_progress_and_resets_on_game_calendar()
    {
        var random = new FixedRoll(0);
        await using var server = await ManagedEventBaselineHost.StartAsync(configureServices: services =>
        {
            ManagedEventBaselineHost.RegisterIsolatedSelection(services);
            services.AddSingleton(Rules);
            services.AddSingleton<ILotteryRandomSource>(random);
        });
        await server.SeedPlayerAsync();

        var at = server.Now.AddDays(((int)DayOfWeek.Thursday - (int)server.Now.DayOfWeek + 7) % 7);
        server.Now = at;
        await EnableAsync(server, at);
        await server.SelectCharacterAsync();
        var entryBoard = Assert.Single(server.SelectedFrames, frame => Is(frame, Board));
        AssertBoard(entryBoard, 3);
        AssertProgress(entryBoard, 0, complete: true);
        Assert.Contains(server.SelectedMessages.OfType<Dfo.Server.Protocol.Game.ManagedEvents.EventInformationMessage>()
            .SelectMany(message => message.Information), entry => entry.EventId == EventId);

        await AssertOpenWithoutGrantAsync();
        await AssertOpenWithoutGrantAsync();
        Assert.Empty(await server.PickMailAsync(1));
        Assert.Equal(0, random.Calls);
        Assert.Empty(await server.SendPickAsync(Draw, [1]));
        Assert.Equal(new byte[] { 0, 2 }, Body(Assert.Single(await server.SendPickAsync(Draw, [100, 0])), Draw));
        Assert.Equal(new byte[] { 0, 2 }, Body(Assert.Single(await server.SendPickAsync(Draw, [1, 0], dungeon: true)), Draw));

        // Repeated submissions, including a new transport sequence, settle the same account cell once.
        await Task.WhenAll(Enumerable.Range(0, 4).Select(i => server.DispatchPickAsync(Draw, [1, 0], (ushort)(5 + i))));
        Assert.Equal(1, random.Calls);
        AssertDraw(Assert.Single(await server.SendPickAsync(Draw, [1, 0], sequence: 5)), 2, 1, 3033);
        await AssertOpenWithoutGrantAsync();
        AssertBoard(Assert.Single(await server.SendPickAsync(Board, [])), 2, new LuckyPickCell(1, 3033));
        AssertDraw(Assert.Single(await server.SendPickAsync(Draw, [2, 0])), 1, 2, 3033);
        AssertDraw(Assert.Single(await server.SendPickAsync(Draw, [3, 0])), 0, 3, 3033);
        Assert.Equal(new byte[] { 0, 2 }, Body(Assert.Single(await server.SendPickAsync(Draw, [4, 0])), Draw));
        Assert.Equal(["3033:8", "3033:8", "3033:8"], await server.PickMailAsync(1));

        await server.ConnectOtherPickCharacterAsync();
        AssertBoard(Assert.Single(await server.SendPickAsync(Board, [])), 0, new(1, 3033), new(2, 3033), new(3, 3033));
        Assert.Empty(await server.PickMailAsync(47));
        server.Now = at.AddDays(1);
        AssertDraw(Assert.Single(await server.SendPickAsync(Draw, [4, 0])), 2, 4, 3034);
        Assert.Equal(3, random.Calls);
        Assert.Equal(["3034:2"], await server.PickMailAsync(47));
        AssertBoard(Assert.Single(await server.SendPickAsync(Board, [])), 2,
            new(1, 3033), new(2, 3033), new(3, 3033), new(4, 3034));

        server.Now = at.AddDays(7);
        AssertBoard(Assert.Single(await server.SendPickAsync(Board, [])), 3);
        AssertDraw(Assert.Single(await server.SendPickAsync(Draw, [1, 0])), 2, 1, 3033);
        Assert.Equal(4, random.Calls);
        await server.SetAsync("lucky-pick", EventOperation.Disable);
        Assert.Equal(new byte[] { 0, 2 }, Body(Assert.Single(await server.SendPickAsync(Draw, [9, 0])), Draw));
        Assert.Equal(["3034:2", "3033:8"], await server.PickMailAsync(47));
        Assert.Equal(new byte[] { 0, 2 }, Body(Assert.Single(await server.SendPickAsync(Chance, [])), Chance));

        // A21 closes an already-open window on 0254, so a click must receive only the silent 0256.
        async Task AssertOpenWithoutGrantAsync() =>
            Assert.Equal(new byte[] { 0, 2 }, Body(Assert.Single(await server.SendPickAsync(Chance, [])), Chance));
    }

    [Fact]
    public async Task Weekly_board_survives_wednesday_reset_and_clears_at_thursday_0600()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync(configureServices: services =>
        {
            services.AddSingleton(Rules);
            services.AddSingleton<ILotteryRandomSource>(new FixedRoll(0));
        });
        await server.SeedPlayerAsync();
        await server.ConnectPlayerAsync();
        await EnableAsync(server, server.Now);

        var gameTime = server.Now.ToOffset(TimeSpan.FromHours(8));
        var daysToWednesday = ((int)DayOfWeek.Wednesday - (int)gameTime.DayOfWeek + 7) % 7;
        var wednesdayReset = new DateTimeOffset(gameTime.Date.AddDays(daysToWednesday).AddHours(6), gameTime.Offset);
        var thursdayReset = wednesdayReset.AddDays(1);
        var cell = new LuckyPickCell(1, 3033);

        await AssertSnapshotAsync(wednesdayReset.AddSeconds(-1), 3);
        AssertDraw(Assert.Single(await server.SendPickAsync(Draw, [1, 0])), 2, 1, 3033);
        await AssertSnapshotAsync(wednesdayReset, 3, cell);
        await AssertSnapshotAsync(thursdayReset.AddSeconds(-1), 3, cell);
        await AssertSnapshotAsync(thursdayReset, 3);
        Assert.Equal(["3033:8"], await server.PickMailAsync(1));

        async Task AssertSnapshotAsync(DateTimeOffset at, int remaining, params LuckyPickCell[] cells)
        {
            server.Now = at;
            AssertBoard(Assert.Single(await server.SendPickAsync(Board, [])), remaining, cells);
        }
    }

    [PvfFact]
    public async Task Earned_chances_use_real_entry_and_clear_settlement_with_account_daily_reset_and_weekend_cap()
    {
        const int recommendedDungeon = 104;
        var random = new FixedRoll(0);
        await using var server = await ManagedEventBaselineHost.StartAsync(
            realArchive: new PvfContentOptions().ResolveArchivePath()!,
            configureServices: services =>
            {
                ManagedEventBaselineHost.RegisterIsolatedSelection(services);
                services.AddSessionEntryParticipant<LuckyPickLoginParticipant>();
                services.AddSingleton(Rules with { EarnedChances = true });
                services.AddSingleton<ILuckyPickProgressContentSource>(new MatchingProgressContent());
                services.AddSingleton<ILotteryRandomSource>(random);
            });
        await server.SeedPlayerAsync();
        var thursday = server.Now.AddDays(((int)DayOfWeek.Thursday - (int)server.Now.DayOfWeek + 7) % 7);
        server.Now = thursday;
        await EnableAsync(server, thursday);
        await server.ConnectPlayerAsync();
        await ExpectBoardAsync(0, 0, false);

        await server.ReselectPickCharacterAsync();
        var entry = Assert.Single(server.SelectedFrames, frame => Is(frame, Board));
        AssertBoard(entry, 1);
        AssertProgress(entry, 0, complete: false);
        AssertDraw(Assert.Single(await server.SendPickAsync(Draw, [1, 0])), 0, 1, 3033);
        await server.ReselectPickCharacterAsync();
        await ExpectBoardAsync(0, 0, false, new LuckyPickCell(1, 3033));
        await server.SendClearResultAsync(dungeonId: recommendedDungeon, practice: true);
        await server.SendClearResultAsync(dungeonId: 3);
        await ExpectBoardAsync(0, 0, false, new LuckyPickCell(1, 3033));
        await server.SettleAndReplayPickClearAsync(recommendedDungeon);
        await ExpectBoardAsync(0, 1, false, new LuckyPickCell(1, 3033));
        await server.SendClearResultAsync(dungeonId: recommendedDungeon);
        await ExpectBoardAsync(1, 2, false, new LuckyPickCell(1, 3033));
        Assert.Contains(await server.TownReturnAsync(), frame => frame.Contains(" 1:0254 ", StringComparison.Ordinal));

        server.Now = thursday.AddDays(2);
        await ExpectBoardAsync(0, 0, false, new LuckyPickCell(1, 3033));
        await server.ReselectPickCharacterAsync();
        await ExpectBoardAsync(2, 0, false, new LuckyPickCell(1, 3033));
        for (var i = 0; i < 12; i++)
            await server.SendClearResultAsync(dungeonId: recommendedDungeon);
        await ExpectBoardAsync(12, 10, true, new LuckyPickCell(1, 3033));

        server.Now = thursday.AddDays(7);
        await ExpectBoardAsync(0, 0, false);
        await server.ReselectPickCharacterAsync();
        await ExpectBoardAsync(1, 0, false);
        Assert.Equal(1, random.Calls);
        Assert.Equal(["3033:8"], await server.PickMailAsync(1));

        async Task ExpectBoardAsync(int remaining, int clears, bool complete, params LuckyPickCell[] cells)
        {
            var frame = Assert.Single(await server.SendPickAsync(Board, []));
            AssertBoard(frame, remaining, cells);
            AssertProgress(frame, clears, complete);
        }
    }

    [Fact]
    public async Task Mail_failure_rolls_back_revealed_cell_and_chance()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync(configureServices: services =>
        {
            services.AddSingleton(Rules);
            services.AddSingleton<ILotteryRandomSource>(new FixedRoll(0));
        });
        await server.SeedPlayerAsync();
        await server.ConnectPlayerAsync();
        await EnableAsync(server, server.Now);
        await server.ExecutePickSqlAsync("""
            CREATE TRIGGER test_pick_reject_mail BEFORE INSERT ON mailbox_messages
            BEGIN SELECT RAISE(ABORT, 'pick mail test failure'); END;
            """);
        var failure = await Assert.ThrowsAnyAsync<Exception>(async () => await server.DispatchPickAsync(Draw, [1, 0], 5));
        Assert.Contains("pick mail test failure", failure.ToString());
        Assert.Empty(await server.PickMailAsync(1));
        await server.ExecutePickSqlAsync("DROP TRIGGER test_pick_reject_mail;");
        await server.ConnectPlayerAsync();
        AssertBoard(Assert.Single(await server.SendPickAsync(Board, [])), 3);
        AssertDraw(Assert.Single(await server.SendPickAsync(Draw, [1, 0])), 2, 1, 3033);
        Assert.Equal(["3033:8"], await server.PickMailAsync(1));
    }

    [PvfFact]
    public async Task Default_pvf_prizes_can_be_activated_and_delivered_to_mail()
    {
        await using var host = await GmTestHost.StartAsync(realContent: true,
            configureServices: services => services.AddSingleton(LuckyPickRules.Defaults() with { EarnedChances = false }));
        await GmTestPlayers.SeedAsync(host);
        var csrf = await host.SignInAsync();
        var at = DateTimeOffset.UtcNow;
        using var configure = await host.PostAsync("/api/gm/v1/events", csrf,
            new EventChange(EventId, 0, "configure", "幸运抽签", "幸运抽签", "", "", "", at.AddHours(-1), at.AddHours(1)));
        Assert.True(configure.IsSuccessStatusCode, await configure.Content.ReadAsStringAsync());
        using var enable = await host.PostAsync("/api/gm/v1/events", csrf, new EventChange(EventId, 1, "enable"));
        Assert.True(enable.IsSuccessStatusCode, await enable.Content.ReadAsStringAsync());
        var user = await GmTestPlayers.ConnectAsync(host, 1, 10128);
        var session = GmTestPlayers.Publish(host, user, 1, 1, 10128);
        await ManagedEventBaselineHost.DispatchPickAsync(host.Services, user.Connection, Draw, [0, 0], 1);
        var result = Assert.Single(await host.ReadAsync("SELECT item_template_id || ':' || item_count FROM mailbox_attachments;"));
        Assert.Contains(result, new[] { "3030:8", "3032:4", "3031:2" });
        GmTestPlayers.Cleanup(host, session);
    }

    private static async Task EnableAsync(ManagedEventBaselineHost server, DateTimeOffset at)
    {
        var edit = ManagedEventBaselineHost.Edit("lucky-pick") with { Start = at.AddDays(-1), End = at.AddDays(15) };
        using var configured = await server.ChangeAsGmAsync(new(EventId, 0, "configure", edit.Title, edit.ShortName,
            edit.Description, edit.StartNotice, edit.EndNotice, edit.Start, edit.End));
        Assert.True(configured.IsSuccessStatusCode, await configured.Content.ReadAsStringAsync());
        using var enabled = await server.ChangeAsGmAsync(new(EventId, 1, "enable"));
        Assert.True(enabled.IsSuccessStatusCode, await enabled.Content.ReadAsStringAsync());
    }

    private static void AssertBoard(byte[] frame, int remaining, params LuckyPickCell[] cells)
    {
        var body = Body(frame, Board);
        Assert.Equal(10 + 6 * cells.Length, body.Length);
        Assert.Equal(1, body[0]);
        Assert.Equal(remaining, BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(1)));
        Assert.Equal(cells.Length, BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(3)));
        for (var i = 0; i < cells.Length; i++)
        {
            Assert.Equal(cells[i].Key, BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(5 + 6 * i)));
            Assert.Equal(cells[i].ItemId, BinaryPrimitives.ReadInt32LittleEndian(body.AsSpan(7 + 6 * i)));
        }
    }

    private static void AssertProgress(byte[] frame, int clears, bool complete)
    {
        var body = Body(frame, Board);
        Assert.Equal(clears, BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(body.Length - 5)));
        Assert.Equal(0, BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(body.Length - 3)));
        Assert.Equal(complete ? (byte)1 : (byte)0, body[^1]);
    }

    private sealed class MatchingProgressContent : ILuckyPickProgressContentSource
    {
        public bool HasRecommendedClearMilestones => true;
    }

    private static void AssertDraw(byte[] frame, int remaining, ushort cell, int item)
    {
        var body = Body(frame, Draw);
        Assert.Equal(11, body.Length);
        Assert.Equal(1, body[0]);
        Assert.Equal(remaining, BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(1)));
        Assert.Equal(cell, BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(3)));
        Assert.Equal(1, BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(5)));
        Assert.Equal(item, BinaryPrimitives.ReadInt32LittleEndian(body.AsSpan(7)));
    }

    internal static bool Is(byte[] frame, ushort type) => frame[0] == 1
        && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == type;

    private static byte[] Body(byte[] frame, ushort type)
    {
        Assert.True(Is(frame, type));
        return frame[15..];
    }

    private sealed class FixedRoll(int roll) : ILotteryRandomSource
    {
        public int Calls { get; private set; }
        public long NextInt64(long exclusiveUpperBound)
        {
            Calls++;
            Assert.InRange((long)roll, 0, exclusiveUpperBound - 1);
            return roll;
        }
    }
}

internal sealed partial class ManagedEventBaselineHost
{
    public Task<List<string>> PickMailAsync(int characterId) => host.ReadAsync($"""
        SELECT a.item_template_id || ':' || a.item_count
        FROM mailbox_attachments a JOIN mailbox_messages m ON a.message_id=m.message_id
        WHERE m.receiver_character_id={characterId} ORDER BY a.attachment_id;
        """);

    public Task ExecutePickSqlAsync(string sql) => host.ExecuteAsync(sql);

    public async Task ReselectPickCharacterAsync()
    {
        GmTestPlayers.Cleanup(host, Session);
        outbound.Clear();
        await SelectCharacterAsync();
    }

    public async Task SettleAndReplayPickClearAsync(int dungeonId)
    {
        var run = await PrepareSettlingRunAsync(dungeonId: dungeonId);
        await SendPreparedClearResultAsync();
        await WriteAsync(async () =>
        {
            await Get<ILuckyPickDomainService>().RecordClearAsync(Session.AccountId, run.RunId.Value, dungeonId, 86, Now, default);
            return true;
        });
    }

    public async Task ConnectOtherPickCharacterAsync()
    {
        GmTestPlayers.Cleanup(host, Session);
        user = await GmTestPlayers.ConnectAsync(host, 1, TownPort);
        session = GmTestPlayers.Publish(host, user, 1, 47, TownPort);
    }

    public async Task<byte[][]> SendPickAsync(ushort type, byte[] body, ushort sequence = 1, bool dungeon = false)
    {
        if (dungeon) await SetDungeonParticipationAsync(true);
        outbound.Clear();
        try
        {
            await DispatchPickAsync(type, body, sequence);
            return SelectedFrames.Where(frame => LuckyPickFlowTests.Is(frame, 0x0254)
                || LuckyPickFlowTests.Is(frame, 0x0255) || LuckyPickFlowTests.Is(frame, 0x0256)).ToArray();
        }
        finally
        {
            if (dungeon) await SetDungeonParticipationAsync(false);
        }
    }

    public Task DispatchPickAsync(ushort type, byte[] body, ushort sequence) =>
        DispatchPickAsync(Services, Connection, type, body, sequence);

    internal static async Task DispatchPickAsync(IServiceProvider services, NetworkConnectionContext connection,
        ushort type, byte[] body, ushort sequence)
    {
        var registration = services.GetServices<GameMessageDecoderRegistration>().Single(row => row.Selector == 1 && row.Type == type);
        var decoder = (IGameMessageDecoder)services.GetRequiredService(registration.DecoderType);
        if (decoder.Decode(new(1, type, 0, sequence), body) is { } message)
            await services.GetRequiredService<INetworkMessageDispatcher>().DispatchAsync(new(connection), message, default);
    }
}
