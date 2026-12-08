using System.Buffers.Binary;
using System.Text;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Networking.Tests.Characterization;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Networking.Tests.Integration;

[Collection(CharacterizationCollection.Name)]
public sealed class YundyRunWireTests
{
    private const int EventId = 2504;
    private const string Placement = "[map]2 0[/map][npc]20203 `left` 570 270 0[/npc]";

    [PvfFact]
    public async Task Town_entry_runs_on_a_native_track_and_settles_once_before_returning()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var clock = new RaceClock();
        await using var server = await CharacterizationHost.StartAsync(new()
        {
            Clock = clock,
            Settings = new Dictionary<string, string?>
            {
                ["YundyRun:Enabled"] = "true", ["YundyRun:GrantRewards"] = "true", ["YundyRun:DailyEntries"] = "2",
            },
        }, ct);
        await OpenAsync(server, clock.GetUtcNow(), ct);
        using var player = await server.EnterWorldAsync("runner", "yundy-runner", "Runner", ct,
            () => SetLevelAsync(server, 1, 17, ct));
        var runs = server.Services.DungeonRuns();
        var owner = new CharacterId(1);
        Assert.Contains(player.Frames, HasNativeEvent);
        Assert.Contains(player.Frames, frame => HasRemaining(frame, 2));

        await player.SendAsync(0x04B4, Report(2, 0, 50, 50), ct);
        await player.FenceAsync(ct);
        Assert.Equal(0L, await InventoryRewardAsync(server, 1, ct));

        await StartAsync(player, ct, native: true);
        var run = Assert.IsType<DungeonRunState>(runs.Find(owner));
        Assert.IsType<DungeonRunMode.YundyRun>(run.Layout.Mode);
        Assert.InRange(run.CurrentRoomMapId, 80000, 80004);
        Assert.False(run.Layout.ConsumesFatigue);
        Assert.Equal(0, run.Layout.ExperienceWeight);
        Assert.Null(run.ModeState);
        await player.SendAsync(0x04B4, Report(2, 0, 50, 50), ct);
        await player.FenceAsync(ct);
        Assert.Equal(0L, await InventoryRewardAsync(server, 1, ct));

        await LoadAsync(player, ct);
        Assert.IsType<DungeonRunModeState.YundyRun>(runs.Find(owner)?.ModeState);
        await player.SendAsync(0x04B4, Report(1, 41), ct);
        await player.SendAsync(0x04B4, Report(2, 0, 50, 50), ct);
        await player.FenceAsync(ct);
        var rejected = Assert.IsType<DungeonRunModeState.YundyRun>(runs.Find(owner)?.ModeState);
        Assert.Equal(0, rejected.ReportedPickups);
        Assert.False(rejected.Settled);

        await player.SendAsync(0x04B4, Report(1, 10), ct);
        await player.FenceAsync(ct);
        Assert.Equal(10, Assert.IsType<DungeonRunModeState.YundyRun>(runs.Find(owner)?.ModeState).ReportedPickups);

        clock.Advance(TimeSpan.FromSeconds(30));
        // The cumulative total is corroborated by ten prior pickups and three still pending.
        await player.SendAsync(0x04B4, Report(2, 3, 400, 50), ct);
        await player.FenceAsync(ct);
        Assert.DoesNotContain(player.Frames, HasFragmentUpdate);
        Assert.Equal(63L, await InventoryRewardAsync(server, 1, ct));
        await player.SendAsync(0x04B4, Report(2, 3, 63, 50), ct);
        await ReturnAsync(player, ct);
        Assert.Contains(player.Frames, frame => HasRemaining(frame, 1));
        var returned = player.Frames.SkipWhile(frame => !HasRemaining(frame, 1)).ToArray();
        Assert.Single(returned, HasFragmentUpdate);
        Assert.Single(player.Frames, HasFragmentUpdate);
        Assert.DoesNotContain(returned, frame => frame.Is(0, 0x01F7));
        Assert.Null(runs.Find(owner));
        Assert.Equal(63L, await InventoryRewardAsync(server, 1, ct));
        Assert.Empty(await RewardsAsync(server, ct));

        await player.SendAsync(0x0015, Ints(490003405, 1, 101214, 20203), ct);
        var purchase = await player.ReadUntilAsync(frame => frame.Is(1, 0x0015), ct);
        Assert.True(purchase.Body[0] == 1, Convert.ToHexString(purchase.Body));
        await player.SendAsync(0x0011, Chat("!yundyrun exchange 5"u8), ct);
        await ReadNoticeAsync(player, "已兑换道具 490003405", ct);
        var balances = await server.QueryAsync("""
            SELECT id,count FROM item_slots WHERE id IN (490003405,490003423) ORDER BY id;
            """, ct);
        Assert.Collection(balances,
            reward => Assert.Equal(new object[] { 490003405L, 2L }, reward),
            fragments => Assert.Equal(new object[] { 490003423L, 53L }, fragments));

        // Abandoning a loaded run charges an entry and does not turn interim pickups into mail.
        await StartAsync(player, ct);
        await LoadAsync(player, ct);
        var beforeAbandon = player.Frames.Count();
        await player.SendAsync(0x04B4, Report(1, 5), ct);
        await ReturnAsync(player, ct);
        Assert.Contains(player.Frames, frame => HasRemaining(frame, 0));
        Assert.DoesNotContain(player.Frames.Skip(beforeAbandon), HasFragmentUpdate);
        Assert.Equal(53L, await InventoryRewardAsync(server, 1, ct));
        Assert.Empty(await RewardsAsync(server, ct));
        await player.SendAsync(0x0011, EntryChat(), ct);
        await ReadNoticeAsync(player, "今日入场次数已用完", ct);
        Assert.Null(runs.Find(owner));

        var (mId, ticket) = await server.IssueTicketAsync("yundy-runner", ct);
        using var other = await server.ConnectAsync("other runner", ct);
        await other.LoginAsync(mId, ticket, ct);
        await other.CreateCharacterAsync("RunnerOther", ct);
        await SetLevelAsync(server, 2, 17, ct);
        await FillMaterialBagAsync(server, 2, ct);
        await other.SelectCharacterAsync(ct, rosterIndex: 1);
        Assert.Contains(other.Frames, frame => HasRemaining(frame, 0));
        await other.SendAsync(0x0011, EntryChat(), ct);
        await ReadNoticeAsync(other, "今日入场次数已用完", ct);
        Assert.Null(runs.Find(new CharacterId(2)));
        var attempts = await server.QueryAsync("SELECT COUNT(*) FROM event_consumed_runs WHERE event_id=6001;", ct);
        Assert.Equal(2L, Assert.Single(attempts)[0]);

        clock.Advance(TimeSpan.FromDays(1));
        await StartAsync(other, ct);
        await LoadAsync(other, ct);
        clock.Advance(TimeSpan.FromSeconds(76));
        await other.SendAsync(0x04B4, Report(2, 16, 66, 50), ct);
        await ReturnAsync(other, ct);
        Assert.DoesNotContain(other.Frames, HasFragmentUpdate);
        Assert.Empty(await RewardsAsync(server, ct));

        await StartAsync(other, ct);
        await LoadAsync(other, ct);
        clock.Advance(TimeSpan.FromSeconds(20));
        await other.SendAsync(0x04B4, Report(2, 7, 7), ct);
        await ReturnAsync(other, ct);
        Assert.DoesNotContain(other.Frames, HasFragmentUpdate);
        Assert.Equal(0L, await InventoryRewardAsync(server, 2, ct));
        Assert.Equal(7L, Assert.Single(await RewardsAsync(server, ct))[0]);
    }

    [PvfFact]
    public async Task A_closed_activity_and_an_underlevel_character_leave_no_entry()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using (var closed = await CharacterizationHost.StartAsync(null, ct))
        {
            using var player = await closed.EnterWorldAsync("closed", "yundy-closed", "RunClosed", ct);
            await player.SendAsync(0x0011, EntryChat(), ct);
            await ReadNoticeAsync(player, "活动未开放", ct);
            Assert.Null(closed.Services.DungeonRuns().Find(new CharacterId(1)));
        }

        await using var open = await CharacterizationHost.StartAsync(new()
        {
            Settings = new Dictionary<string, string?> { ["YundyRun:Enabled"] = "true" },
        }, ct);
        await OpenAsync(open, CharacterizationHost.Now, ct);
        using var low = await open.EnterWorldAsync("low", "yundy-low", "RunLow", ct,
            () => SetLevelAsync(open, 1, 16, ct));
        await low.SendAsync(0x0011, EntryChat(), ct);
        await ReadNoticeAsync(low, "需要达到 17 级", ct);
        Assert.Null(open.Services.DungeonRuns().Find(new CharacterId(1)));
        Assert.Empty(await open.QueryAsync("SELECT run_id FROM event_consumed_runs WHERE event_id=6001;", ct));
    }

    [PvfFact]
    public async Task Shop_npc_follows_managed_event_inside_the_Seria_room()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var now = CharacterizationHost.Now;
        await using var server = await CharacterizationHost.StartAsync(new()
        {
            Settings = new Dictionary<string, string?> { ["YundyRun:Enabled"] = "true" },
        }, ct);
        var revision = await ConfigureAsync(server, now, ct);
        using var player = await server.EnterWorldAsync("npc", "yundy-npc", "YundyNpc", ct,
            () => SetLevelAsync(server, 1, 17, ct));
        Assert.DoesNotContain(player.Frames, frame => IsPlacement(frame) && frame.Body[0] == 1);
        await ExpectShopRefusedAsync();
        await RefreshAsync("enable", [2, 1]);
        await RefreshAsync("disable", [2]);
        await ExpectShopRefusedAsync();
        await RefreshAsync("enable", [2, 1]);

        await player.SendAsync(0x0024, [2, 2, 0x3A, 0x02, 0x0E, 0x01], ct);
        await player.FenceAsync(ct);
        await ExpectShopRefusedAsync();
        var before = player.Frames.Count();
        await player.SendAsync(0x0024, [2, 0, 0x3A, 0x02, 0x0E, 0x01], ct);
        await player.ReadUntilAsync(frame => IsPlacement(frame) && frame.Body[0] == 1, ct);
        Assert.Equal(new byte[] { 2, 1 }, player.Frames.Skip(before).Where(IsPlacement).Select(frame => frame.Body[0]));

        async Task ExpectShopRefusedAsync()
        {
            await player.SendAsync(0x0015, Ints(490003405, 1, 101214, 20203), ct);
            var reply = await player.ReadUntilAsync(frame => frame.Is(1, 0x0015), ct);
            Assert.Equal(0, reply.Body[0]);
            Assert.Equal(0, reply.Body[1]); // Shop unavailable, rather than the insufficient-materials reply.
        }

        async Task RefreshAsync(string action, byte[] operations)
        {
            var prior = player.Frames.Count();
            revision = await ChangeAsync(server, new(EventId, revision, action), now, ct);
            await player.ReadUntilAsync(frame => IsPlacement(frame) && frame.Body[0] == operations[^1], ct);
            await player.FenceAsync(ct);
            Assert.Equal(operations, player.Frames.Skip(prior).Where(IsPlacement).Select(frame => frame.Body[0]));
            Assert.Contains(player.Frames.Skip(prior), frame => HasRemaining(frame, action == "enable" ? (byte)3 : (byte)0));
            Assert.Equal(action == "enable", player.Frames.Skip(prior).Any(HasNativeEvent));
        }
    }

    private static bool IsPlacement(WireFrame frame) =>
        frame.Is(0, 0x027F) && frame.Body.Length > 5 && Encoding.ASCII.GetString(frame.Body[5..]) == Placement;

    private static bool HasFragmentUpdate(WireFrame frame) => frame.Is(0, 0x000E)
        && frame.Body.IndexOf(BitConverter.GetBytes(YundyRun.RewardItemId)) >= 0;

    private static Task<long> ConfigureAsync(CharacterizationHost server, DateTimeOffset now, CancellationToken ct) =>
        ChangeAsync(server, new(EventId, 0, "configure", "Yundy Run", "Yundy Run", "", "", "", now.AddDays(-1), now.AddDays(3)), now, ct);

    private static async Task OpenAsync(CharacterizationHost server, DateTimeOffset now, CancellationToken ct)
    {
        var revision = await ConfigureAsync(server, now, ct);
        await ChangeAsync(server, new(EventId, revision, "enable"), now, ct);
    }

    private static Task<long> ChangeAsync(CharacterizationHost server, EventChange change, DateTimeOffset now, CancellationToken ct) =>
        TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, async () =>
        {
            var manager = server.Services.GetRequiredService<IEventManagementDomainService>();
            var events = server.Services.GetRequiredService<IEventService>();
            var changed = await manager.ChangeAsync(change, "yundy-run-wire", now, ct);
            var revision = changed.Entries.Single(entry => entry.EventId == EventId).Revision;
            await events.EnqueueAsync(new ManagedEventConfigurationChanged(EventId, revision), ct);
            return revision;
        }));

    private static bool HasRemaining(WireFrame frame, byte count) =>
        frame.Is(0, 0x049A) && frame.Body.SequenceEqual(new byte[] { 0x71, 0x17, 0, 0, count });

    private static bool HasNativeEvent(WireFrame frame) =>
        frame.Is(0, 0x006C) && frame.Body.IndexOf(new byte[] { 0x0E, 0x01, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }) >= 0;

    private static async Task StartAsync(WireClient player, CancellationToken ct, bool native = false)
    {
        if (native)
        {
            // The NPC asks for its directed DGN, then requests native Normal difficulty.
            await player.SendAsync(0x000F, BitConverter.GetBytes(YundyRun.DungeonId), ct);
            await player.SendAsync(0x0010, [.. BitConverter.GetBytes(YundyRun.DungeonId), .. new byte[11]], ct);
            var selectionOpened = await player.ReadUntilAsync(frame => frame.Is(1, 0x000F), ct);
            Assert.Equal(1, selectionOpened.Body[0]);
        }
        else
        {
            await player.SendAsync(0x0011, EntryChat(), ct);
        }
        var dungeon = await player.ReadUntilAsync(frame => frame.Is(0, 0x001C) || frame.Is(0, 0x01F7), ct);
        Assert.True(dungeon.Is(0, 0x001C), dungeon.Body.Length > 5 ? Encoding.UTF8.GetString(dungeon.Body[5..]) : "Entry notice");
        Assert.Equal(YundyRun.DungeonId, BinaryPrimitives.ReadInt32LittleEndian(dungeon.Body));
        await player.ReadUntilAsync(frame => frame.Is(0, 0x001D), ct);
    }

    private static async Task LoadAsync(WireClient player, CancellationToken ct)
    {
        await player.SendAsync(0x0025, new byte[8], ct);
        await player.ReadUntilAsync(frame => frame.Is(0, 0x001E), ct);
    }

    private static async Task ReturnAsync(WireClient player, CancellationToken ct)
    {
        await player.SendAsync(0x002A, [], ct);
        var response = await player.ReadUntilAsync(frame => frame.Is(1, 0x002A), ct);
        Assert.Equal(new byte[] { 1 }, response.Body.ToArray());
        await player.FenceAsync(ct);
    }

    private static async Task<string> ReadNoticeAsync(WireClient player, string phrase, CancellationToken ct)
    {
        var frame = await player.ReadUntilAsync(value => IsNotice(value, phrase), ct);
        return Encoding.UTF8.GetString(frame.Body[5..]);
    }

    private static bool IsNotice(WireFrame frame, string phrase) => frame.Is(0, 0x01F7) && frame.Body.Length > 5
        && frame.Body[0] == 2 && Encoding.UTF8.GetString(frame.Body[5..]).Contains(phrase, StringComparison.Ordinal);

    private static Task<IReadOnlyList<object?[]>> RewardsAsync(CharacterizationHost server, CancellationToken ct) =>
        server.QueryAsync("SELECT item_count FROM mailbox_attachments WHERE item_template_id=490003423;", ct);

    private static async Task<long> InventoryRewardAsync(CharacterizationHost server, int character, CancellationToken ct) =>
        Assert.IsType<long>(Assert.Single(await server.QueryAsync($"""
            SELECT coalesce(sum(count),0) FROM item_slots WHERE owner_scope='character' AND owner_id={character} AND id=490003423;
            """, ct))[0]);

    private static Task FillMaterialBagAsync(CharacterizationHost server, int character, CancellationToken ct)
    {
        const int filler = 3050;
        var core = new byte[82];
        core[0] = 4;
        BinaryPrimitives.WriteInt32LittleEndian(core.AsSpan(1), filler);
        BinaryPrimitives.WriteInt32LittleEndian(core.AsSpan(5), 1);
        BinaryPrimitives.WriteInt32LittleEndian(core.AsSpan(21), -1);
        core[66] = 0xFF;
        // Materials can also occupy the six quick slots when their normal tab is full.
        var slots = Enumerable.Range(121, 56).Concat(Enumerable.Range(3, 6));
        return server.ExecuteSqlAsync(string.Join("\n", slots.Select(slot => $"""
            INSERT INTO items(item_core) VALUES (X'{Convert.ToHexString(core)}');
            INSERT OR IGNORE INTO item_slots(owner_scope,owner_id,list_type,slot_index,kind,id,core_uid,count)
            VALUES ('character',{character},0,{slot},'template',{filler},last_insert_rowid(),1);
            """)), ct);
    }

    private static Task SetLevelAsync(CharacterizationHost server, int character, int level, CancellationToken ct)
    {
        var scale = server.Services.GetRequiredService<IExperienceRuleService>().CharacterScale();
        return server.ExecuteSqlAsync($"""
            UPDATE characters SET level={level},exp={scale.ExperienceForLevel((byte)level)},tutorial_completed=1,last_inn_town_id=2
            WHERE character_id={character};
            """, ct);
    }

    private static byte[] Ints(int a, int b, int c, int d) =>
        [.. BitConverter.GetBytes(a), .. BitConverter.GetBytes(b), .. BitConverter.GetBytes(c), .. BitConverter.GetBytes(d)];

    private static byte[] EntryChat() => Chat("!yundyrun"u8);

    private static byte[] Chat(ReadOnlySpan<byte> text) =>
        [3, 0, 0, 0, 0, 0, 0, .. BitConverter.GetBytes(text.Length), .. text];

    private static byte[] Report(byte kind, uint pending, uint total = 0, uint bonus = 0)
    {
        var body = new byte[13];
        BinaryPrimitives.WriteUInt32LittleEndian(body, pending);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(4), total);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(8), bonus);
        body[12] = kind;
        return body;
    }

    private sealed class RaceClock : TimeProvider
    {
        private long ticks;

        public override DateTimeOffset GetUtcNow() => CharacterizationHost.Now.AddTicks(Interlocked.Read(ref ticks));
        public void Advance(TimeSpan elapsed) => Interlocked.Add(ref ticks, elapsed.Ticks);
    }
}
