using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.Dungeons;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Networking.Tests.Characterization;

[Collection(CharacterizationCollection.Name)]
public sealed class BingoWireTests
{
    [PvfFact]
    public async Task Calendar_and_Seria_room_refresh_follow_the_activity_period()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var now = DateTimeOffset.UtcNow;
        await using var server = await CharacterizationHost.StartAsync(new()
        {
            Clock = TimeProvider.System,
            Settings = new Dictionary<string, string?> { ["Bingo:EnableNativeBoard"] = "true" },
        }, ct);
        var events = server.Services.GetRequiredService<IEventManagementDomainService>();
        var domainEvents = server.Services.GetRequiredService<IEventService>();
        var towns = server.Services.GetRequiredService<ITownDefinitionSource>();
        var darkCityStatic = await HasStaticBingoNpcAsync(towns, 2, ct);
        var kronosStatic = await HasStaticBingoNpcAsync(towns, 22, ct);
        long revision = 0;
        Task SetAsync(EventChange change) => TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, async () =>
        {
            var result = await events.ChangeAsync(change, "bingo-npc-test", now, ct);
            revision = result.Entries.Single(entry => entry.EventId == 9696).Revision;
            await domainEvents.EnqueueAsync(new ManagedEventConfigurationChanged(9696, revision), ct);
        }));
        await SetAsync(new(9696, revision, "configure", "Bingo", "Bingo", "", "", "", now.AddDays(-1), now.AddDays(1)));
        using var player = await server.EnterWorldAsync("bingo-npc", "bingo-npc", "BingoNpc", ct,
            () => server.ExecuteSqlAsync("UPDATE characters SET level=30,exp=50000000,tutorial_completed=1;", ct));

        Assert.False(HasBingoCalendar(Assert.Single(player.Frames, IsEventInfo)));

        var outside = new byte[16];
        outside[0] = 102;
        BinaryPrimitives.WriteInt16LittleEndian(outside.AsSpan(2), 1150);
        BinaryPrimitives.WriteInt16LittleEndian(outside.AsSpan(4), 204);
        await player.SendAsync(0x0024, outside, ct);
        await player.FenceAsync(ct);
        var inside = new byte[16];
        inside[0] = 2;
        BinaryPrimitives.WriteInt16LittleEndian(inside.AsSpan(2), 450);
        BinaryPrimitives.WriteInt16LittleEndian(inside.AsSpan(4), 230);
        var beforeEntry = player.Frames.Count();
        await player.SendAsync(0x0024, inside, ct);
        await player.FenceAsync(ct);

        AssertBingoNpcActions(player.Frames.Skip(beforeEntry), darkCityStatic ? [] : [2]);
        var experience = server.Services.GetRequiredService<IExperienceRuleService>().CharacterScale().ExperienceForLevel(86);
        using var alternate = await server.EnterWorldAsync("bingo-jelva", "bingo-jelva", "BingoJelva", ct,
            () => server.ExecuteSqlAsync($"UPDATE characters SET level=86,exp={experience},tutorial_completed=1,last_inn_town_id=22 WHERE character_id=2;", ct));
        await alternate.FenceAsync(ct);
        AssertBingoNpcActions(alternate.Frames, kronosStatic ? [] : [2], townId: 22);

        var beforeEnable = player.Frames.Count();
        var beforeAlternateEnable = alternate.Frames.Count();
        await SetAsync(new(9696, revision, "enable"));
        var opened = await player.ReadUntilAsync(IsEventInfo, ct);
        Assert.True(HasBingoCalendar(opened));
        Assert.True(HasBingoNativeIdentity(opened));
        await player.FenceAsync(ct);
        AssertBingoNpcActions(player.Frames.Skip(beforeEnable), darkCityStatic ? [] : [2, 1]);
        var alternateOpened = await alternate.ReadUntilAsync(IsEventInfo, ct);
        Assert.True(HasBingoNativeIdentity(alternateOpened));
        await alternate.FenceAsync(ct);
        AssertBingoNpcActions(alternate.Frames.Skip(beforeAlternateEnable), kronosStatic ? [] : [2, 1], townId: 22);

        var beforeDisable = player.Frames.Count();
        var beforeAlternateDisable = alternate.Frames.Count();
        await SetAsync(new(9696, revision, "disable"));
        var closed = await player.ReadUntilAsync(IsEventInfo, ct);
        Assert.False(HasBingoCalendar(closed));
        Assert.False(HasBingoNativeIdentity(closed));
        await player.FenceAsync(ct);
        AssertBingoNpcActions(player.Frames.Skip(beforeDisable), darkCityStatic ? [] : [2]);
        var alternateClosed = await alternate.ReadUntilAsync(IsEventInfo, ct);
        Assert.False(HasBingoNativeIdentity(alternateClosed));
        await alternate.FenceAsync(ct);
        AssertBingoNpcActions(alternate.Frames.Skip(beforeAlternateDisable), kronosStatic ? [] : [2], townId: 22);
        var seen = player.Frames.Count();
        await player.SendAsync(0x0024, outside, ct);
        await player.FenceAsync(ct);
        Assert.DoesNotContain(player.Frames.Skip(seen), IsBingoNpc);
    }

    private static bool IsEventInfo(WireFrame frame) => frame.Is(0, 0x006C);

    private static bool HasBingoCalendar(WireFrame frame) =>
        frame.Body.IndexOf(Convert.FromHexString("E025000000000000000000000000010005")) >= 0
        && frame.Body.IndexOf("Bingo"u8) >= 0;

    private static bool IsBingoNpc(WireFrame frame) => frame.Is(0, 0x027F) && frame.Body.Length > 5
        && frame.Body[5..].IndexOf("[/map][npc]3022 "u8) >= 0;

    private static bool HasBingoNativeIdentity(WireFrame frame) =>
        frame.Body.IndexOf(new byte[] { 106, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }) >= 0;

    private static void AssertBingoNpcActions(IEnumerable<WireFrame> frames, byte[] expected, int townId = 2)
    {
        var actual = frames.Where(IsBingoNpc).ToArray();
        Assert.Equal(expected, actual.Select(frame => frame.Body[0]).ToArray());
        var map = Encoding.ASCII.GetBytes(FormattableString.Invariant($"[map]{townId} 0[/map]"));
        Assert.All(actual, frame => Assert.True(frame.Body[5..].StartsWith(map)));
    }

    private static async Task<bool> HasStaticBingoNpcAsync(ITownDefinitionSource towns, byte townId, CancellationToken ct)
    {
        var area = (await towns.GetAsync(townId, ct))?.AreaAt(0);
        Assert.NotNull(area);
        // The unqualified map lookup requires the NPC to be present in both regional variants.
        return (await towns.GetNpcIdsAsync(area.MapPath, ct)).Contains(3022);
    }

    [PvfFact]
    public async Task Recommended_clear_supplies_cubes_and_chat_claim_pays_once_across_character_changes()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var clock = new BingoClock();
        await using var server = await CharacterizationHost.StartAsync(new() { Clock = clock }, ct);

        var experience = server.Services.GetRequiredService<IExperienceRuleService>().CharacterScale().ExperienceForLevel(55);
        using var player = await server.EnterWorldAsync("bingo-player", "bingo", "BingoPlayer", ct,
            () => server.ExecuteSqlAsync($"UPDATE characters SET level=55, exp={experience} WHERE character_id=1;", ct));
        using var other = await server.EnterWorldAsync("bingo-other", "bingo-other", "OtherPlayer", ct);
        await player.MoveToSharedAreaAsync(ct);
        await other.MoveToSharedAreaAsync(ct);

        Assert.Contains("Event closed", await ChatAsync(player, "!bingo", ct));
        Assert.Empty(await server.QueryAsync("SELECT account_id FROM event_bingo_progress;", ct));
        var events = server.Services.GetRequiredService<IEventManagementDomainService>();
        var id = (await events.ListAsync(clock.Now, ct)).Entries.Single(entry => entry.Type == "bingo").EventId;
        await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, async () =>
        {
            await events.ChangeAsync(new EventChange(id, 0, "configure", Title: "Bingo", ShortName: "Bingo",
                Description: "", StartNotice: "", EndNotice: "", StartsAt: clock.Now.AddDays(-1),
                EndsAt: clock.Now.AddDays(14), Parameters: JsonSerializer.SerializeToElement(new { dailyCubes = 3, goldPerLine = 240 })),
                "fixture", clock.Now, ct);
            await events.ChangeAsync(new EventChange(id, 1, "enable"), "fixture", clock.Now, ct);
        }));

        Assert.Contains("0/8", await ChatAsync(player, "!bingo", ct));
        Assert.Contains("not earned", await ChatAsync(player, "!bingo claim 1", ct));
        Assert.Contains("No cube", await ChatAsync(player, "!bingo open 1", ct));
        Assert.Contains("!bingo open <1-5>", await ChatAsync(player, "!bingo open 6", ct));

        await SettleAsync(server, player, clock.Now, practice: true, ct);
        Assert.Contains("daily 0/3", await ChatAsync(player, "!bingo", ct));
        for (var index = 0; index < 4; index++)
            await SettleAsync(server, player, clock.Now, practice: false, ct);
        Assert.Contains("cubes 3 | daily 3/3", await ChatAsync(player, "!bingo", ct));

        var board = (byte[])Assert.Single(await server.QueryAsync("SELECT board FROM event_bingo_progress;", ct))[0]!;
        foreach (var value in board.Take(3))
        {
            var command = $"!bingo open {(value - 1) / 10 + 1}";
            Assert.Contains("Marked", await ChatAsync(player, command, ct));
            var sequence = player.LastOutboundSequence;
            var received = player.Frames.Count();
            await SendChatAsync(player, command, ct, sequence);
            await player.FenceAsync(ct);
            Assert.DoesNotContain(player.Frames.Skip(received), IsBingoLine);
        }
        // Multiple numbers can share a band. With three draws the first complete line is not
        // guaranteed from that band alone. Select it by the remaining cells on later game days.
        for (var day = 0; day < 2 && !(await ChatAsync(player, "!bingo", ct)).Contains("lines 1/8"); day++)
        {
            var marks = Convert.ToInt32(Assert.Single(await server.QueryAsync("SELECT marks FROM event_bingo_progress;", ct))[0]);
            if ((marks & 7) == 7) break;
            clock.Now = clock.Now.AddDays(1);
            Assert.Contains("daily 0/3", await ChatAsync(player, "!bingo", ct));
            for (var index = 0; index < 3; index++)
                await SettleAsync(server, player, clock.Now, practice: false, ct);
            foreach (var value in board.Take(3).Where((_, index) => (marks & (1 << index)) == 0))
                Assert.Contains("Marked", await ChatAsync(player, $"!bingo open {(value - 1) / 10 + 1}", ct));
        }
        Assert.Contains("sent to your mailbox", await ChatAsync(player, "!bingo claim 1", ct));
        Assert.Contains("already claimed", await ChatAsync(player, "!bingo claim 1", ct));
        var totals = Assert.Single(await server.QueryAsync("""
            SELECT COUNT(*), SUM(a.gold_amount), MAX(m.receiver_character_id)
            FROM mailbox_messages m JOIN mailbox_attachments a USING(message_id) WHERE m.delivery_key LIKE 'bingo:%';
            """, ct));
        Assert.Equal(new object[] { 1L, 240L, 1L }, totals);

        await other.FenceAsync(ct);
        Assert.DoesNotContain(other.Frames, IsBingoLine);
        Assert.Contains("cubes 0 | daily 0/3 | lines 0/8", await ChatAsync(other, "!bingo", ct));

        var (mId, ticket) = await server.IssueTicketAsync("bingo", ct);
        using var next = await server.ConnectAsync("same-account", ct);
        await next.LoginAsync(mId, ticket, ct);
        await next.CreateCharacterAsync("BingoSecond", ct);
        await next.SelectCharacterAsync(ct, rosterIndex: 1);
        await next.MoveToSharedAreaAsync(ct);
        Assert.NotEqual(player.WireUserId, next.WireUserId);
        Assert.Contains("claimed 1", await ChatAsync(next, "!bingo", ct));
        Assert.Contains("already claimed", await ChatAsync(next, "!bingo claim 1", ct));

        clock.Now = clock.Now.AddDays(7);
        Assert.Contains("cubes 0 | daily 0/3 | lines 0/8", await ChatAsync(next, "!bingo", ct));
        Assert.Contains("not earned", await ChatAsync(next, "!bingo claim 1", ct));
    }

    [PvfFact]
    public async Task Native_calendar_snapshot_clear_box_paths_quiz_claim_and_reset()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var clock = new BingoClock();
        await using var server = await CharacterizationHost.StartAsync(new()
        {
            Clock = clock,
            Settings = new Dictionary<string, string?> { ["Bingo:EnableNativeBoard"] = "true" },
        }, ct);
        var changes = server.Services.GetRequiredService<IEventManagementDomainService>();
        var events = server.Services.GetRequiredService<IEventService>();
        const int id = 9696;
        Task SetAsync(EventChange change) => TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, async () =>
        {
            var entry = (await changes.ChangeAsync(change, "native-bingo-wire", clock.Now, ct))
                .Entries.Single(x => x.EventId == id);
            Assert.True(entry.Available, entry.UnavailableReason);
            await events.EnqueueAsync(new ManagedEventConfigurationChanged(id, entry.Revision), ct);
        }));
        const string title = "数字揭秘赢好礼";
        await SetAsync(new(id, 0, "configure", title, title, "", "", "", clock.Now.AddDays(-1), clock.Now.AddDays(8),
            JsonSerializer.SerializeToElement(new { dailyCubes = 3, goldPerLine = 1000, boxDropPercent = 100 })));
        var experience = server.Services.GetRequiredService<IExperienceRuleService>().CharacterScale().ExperienceForLevel(55);
        using var player = await server.EnterWorldAsync("native-bingo", "native-bingo", "NativeBingo", ct,
            () => server.ExecuteSqlAsync($"UPDATE characters SET level=55,exp={experience},tutorial_completed=1;", ct));
        await player.MoveToSharedAreaAsync(ct);
        Assert.DoesNotContain(player.Frames, frame => frame.Is(0, 0x01C5));
        var loot = server.Services.GetRequiredService<IMonsterDropDomainService>();
        var dropContext = new MonsterDropContext(DungeonRunId.New(), 3, 9, new(0, 0), 4801,
            DungeonDifficulty.Normal, 1, 55, 3, new(1), [new(new(1), new(1))], DropDrawMultipliers.Default)
        { AllowsActivityMonsterDrops = true };
        async Task<RolledDrop[]> CubesAsync(MonsterDropContext context) =>
            (await loot.GenerateGroundAsync(1, context, ct)).Where(drop => drop.ItemId is >= 10000104 and <= 10000108).ToArray();
        Assert.Empty(await CubesAsync(dropContext));
        await SetAsync(new(id, 1, "enable"));
        var calendar = await player.ReadUntilAsync(IsEventInfo, ct);
        Assert.True(calendar.Body.IndexOf(Convert.FromHexString("E0250000000000000000000000000100")) >= 0);
        Assert.True(calendar.Body.IndexOf(Encoding.UTF8.GetBytes(title)) >= 0);
        byte[] nativeEntry = [106, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];
        Assert.True(calendar.Body.IndexOf(nativeEntry) >= 0);
        var snapshot = await player.ReadUntilAsync(IsNativeSnapshot, ct);
        Assert.True(snapshot.Body[5..86].SequenceEqual(new string('0', 81).Select(c => (byte)c).ToArray()));
        Assert.Equal(0, BoxCounts(snapshot.Body[93..]).Sum());
        AssertResetProgress(snapshot, clears: 0, resets: 0);
        var day = server.Services.GetRequiredService<Dfo.Server.Abstractions.Configuration.IDailyResetRuleService>().PeriodDay(clock.Now);
        Assert.Equal((byte)day.Day, snapshot.Body[0]);

        // Real world-roll contribution: gates, independent repetitions, then TCP kill -> floor -> pickup.
        Assert.Empty(await CubesAsync(dropContext with { AllowsActivityMonsterDrops = false }));
        Assert.Empty(await CubesAsync(dropContext with { RandomDropCount = 0 }));
        Assert.Empty(await CubesAsync(dropContext with { DungeonId = int.MaxValue }));
        Assert.Equal(2, (await CubesAsync(dropContext with
        {
            DrawMultipliers = new(new Dictionary<DropDrawEntry, int> { [DropDrawEntry.World] = 2 })
        })).Length);

        await SettleAsync(server, player, clock.Now, practice: true, ct);
        Assert.Empty(await server.QueryAsync("SELECT * FROM event_bingo_native;", ct));
        await SettleAsync(server, player, clock.Now, practice: false, ct);
        Assert.Equal(new object[] { 0L, 1L }, Assert.Single(await server.QueryAsync(
            "SELECT awarded, cleared_runs FROM event_bingo_native;", ct)));
        Assert.Empty(await server.QueryAsync("SELECT id FROM item_slots WHERE id BETWEEN 10000104 AND 10000108;", ct));

        async Task SettleWithDropAsync()
        {
            var drop = Assert.Single(await CubesAsync(dropContext));
            Assert.Equal(RolledDropDelivery.Ground, drop.Delivery);
            await SettleAsync(server, player, clock.Now, practice: false, ct, drop);
        }
        await SettleWithDropAsync();
        var contents = server.Services.GetRequiredService<ICharacterBusinessInventoryDomainService>();
        async Task<(int Band, ItemReference Item)> BoxAsync()
        {
            for (var band = 0; band < 5; band++)
            {
                var item = await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services,
                    () => contents.FindCarriedItemsAsync(new(1), 10000104 + band, ct)));
                if (item is { Count: > 0 }) return (band, Assert.Single(item));
            }
            throw new InvalidOperationException("No physical Bingo box was picked up.");
        }
        var box = await BoxAsync();
        var period = server.Services.GetRequiredService<Dfo.Server.Abstractions.Configuration.IDailyResetRuleService>();
        Assert.True(box.Item.Snapshot.Lifetime.IsExpired(period.PeriodStart(clock.Now).AddDays(1)));
        Assert.False(box.Item.Snapshot.Lifetime.IsExpired(clock.Now));
        await player.SendAsync(0x034F, [(byte)box.Band], ct);
        var sequence = player.LastOutboundSequence;
        var ack = await player.ReadUntilAsync(frame => frame.Is(1, 0x034F), ct);
        Assert.Equal(11, ack.Body.Length);
        Assert.Equal(1, ack.Body[0]);
        Assert.Equal(0, BoxCounts(ack.Body[1..]).Sum());
        AssertResetProgress(await player.ReadUntilAsync(IsNativeSnapshot, ct), clears: 2, resets: 0);
        var mark = await player.ReadUntilAsync(frame => frame.Is(0, 0x01C6), ct);
        var definition = await server.Services.GetRequiredService<IBingoNativeDefinitionSource>().ReadAsync(ct);
        Assert.NotNull(definition);
        AssertMark(mark, box.Band, definition.Boards[(byte)day.Day]);
        await player.SendAsync(0x034F, [(byte)box.Band], ct, replaySequence: sequence);
        await player.FenceAsync(ct);
        var count = player.Frames.Count();
        await player.SendAsync(0x034F, [(byte)box.Band], ct);
        Assert.Equal(0, (await player.ReadUntilAsync(frame => frame.Is(1, 0x034F), ct)).Body[0]);
        Assert.DoesNotContain(player.Frames.Skip(count), frame => frame.Is(0, 0x01C6));

        // Reuse the normal bag-use action on a picked-up cube, without a second deduction.
        await SettleWithDropAsync();
        box = await BoxAsync();
        var slot = A21InventoryLayout.ToGameSlot(box.Item.BusinessSlot!.Value);
        var use = new byte[11];
        BinaryPrimitives.WriteInt16LittleEndian(use, (short)slot.Index);
        use[2] = (byte)slot.Space;
        BinaryPrimitives.WriteInt32LittleEndian(use.AsSpan(7), box.Item.ItemId);
        await player.SendAsync(0x002C, use, ct);
        Assert.Equal(1, (await player.ReadUntilAsync(frame => frame.Is(1, 0x002C), ct)).Body[0]);
        await player.ReadUntilAsync(frame => frame.Is(0, 0x01C6), ct);
        var empty = await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services,
            () => contents.FindCarriedItemsAsync(new(1), box.Item.ItemId, ct)));
        Assert.Empty(empty!);

        // The A21 client's real right-click emits the 19-byte stackable action 55.
        await SettleWithDropAsync();
        box = await BoxAsync();
        slot = A21InventoryLayout.ToGameSlot(box.Item.BusinessSlot!.Value);
        var rightClick = new byte[19];
        BinaryPrimitives.WriteInt16LittleEndian(rightClick, (short)slot.Index);
        rightClick[2] = (byte)slot.Space;
        BinaryPrimitives.WriteUInt32LittleEndian(rightClick.AsSpan(7), 55);
        await player.SendAsync(0x0204, rightClick, ct);
        var rightClickSequence = player.LastOutboundSequence;
        var rightClickAck = await player.ReadUntilAsync(frame => frame.Is(1, 0x0204), ct);
        Assert.Equal(1, rightClickAck.Body[0]);
        Assert.Equal(8, rightClickAck.Body.Length);
        Assert.Equal(55U, BinaryPrimitives.ReadUInt32LittleEndian(rightClickAck.Body[4..]));
        await player.ReadUntilAsync(frame => frame.Is(0, 0x01C6), ct);
        await player.SendAsync(0x0204, rightClick, ct, replaySequence: rightClickSequence);
        await player.FenceAsync(ct);
        empty = await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services,
            () => contents.FindCarriedItemsAsync(new(1), box.Item.ItemId, ct)));
        Assert.Empty(empty!);

        async Task<WireFrame> SendAsync(ushort type, byte[] body)
        {
            await player.SendAsync(type, body, ct);
            return await player.ReadUntilAsync(frame => frame.Is(1, type), ct);
        }
        Assert.Equal(new byte[] { 0, 0x0E }, (await SendAsync(0x0203, new byte[4])).Body.ToArray());
        var answer = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(answer, definition.Answers[(byte)day.Day]);
        var quiz = await SendAsync(0x0203, answer);
        Assert.Equal(86, quiz.Body.Length);
        Assert.Equal((byte)'1', quiz.Body[5 + 40]);
        Assert.Equal(0, (await SendAsync(0x0202, [])).Body[0]);
        Assert.Equal(0, (await SendAsync(0x02AB, [])).Body[0]);

        // Use the last board to exercise wraparound at the reset threshold through the real protocol.
        var marks = (byte[])Assert.Single(await server.QueryAsync("SELECT marks FROM event_bingo_native;", ct))[0]!;
        Array.Fill(marks, (byte)1, 0, 9);
        await server.ExecuteSqlAsync(
            $"UPDATE event_bingo_native SET marks=X'{Convert.ToHexString(marks)}',cleared_runs=100,board_key=31;", ct);
        Assert.Equal(1, (await SendAsync(0x0202, [])).Body[0]);
        AssertResetProgress(await player.ReadUntilAsync(IsNativeSnapshot, ct), clears: 100, resets: 1);
        Assert.Equal(0, (await SendAsync(0x0202, [])).Body[0]);
        Assert.Equal(new object[] { 490002717L, 1L, 0L }, Assert.Single(await server.QueryAsync("""
            SELECT a.item_template_id, a.item_count, a.gold_amount
            FROM mailbox_messages m JOIN mailbox_attachments a USING(message_id) WHERE m.delivery_key LIKE 'bingo-native:%';
            """, ct)));
        Assert.Equal(new byte[] { 1, 0, 0 }, (await SendAsync(0x02AB, [])).Body.ToArray());
        var reset = await player.ReadUntilAsync(IsNativeSnapshot, ct);
        AssertResetProgress(reset, clears: 100, resets: 0);
        Assert.Equal(1, reset.Body[0]);
        Assert.All(reset.Body[5..86].ToArray(), mark => Assert.Equal((byte)'0', mark));
        Assert.Equal(0, (await SendAsync(0x02AB, [])).Body[0]);
        Assert.Equal(new object[] { 1L, 0L }, Assert.Single(await server.QueryAsync(
            "SELECT reset_used,claimed_through FROM event_bingo_native;", ct)));

        var delivery = server.Services.GetRequiredService<IItemDeliveryDomainService>();
        var receipt = await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services,
            () => delivery.GrantByMailAsync(new(1), new(1), [new(10000104, 100), new(3037, 1)], "Bingo mail fixture", ct)));
        var mail = Assert.Single(receipt.MailIds);

        async Task<WireFrame[]> ClaimAttachmentAsync(long messageId, int itemId, bool accepted)
        {
            var attachment = (long)Assert.Single(await server.QueryAsync(
                $"SELECT attachment_id FROM mailbox_attachments WHERE message_id={messageId} AND item_template_id={itemId};", ct))[0]!;
            var start = player.Frames.Count();
            var body = new byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(body, checked((uint)attachment + 0x40000000));
            Assert.Equal(accepted ? 1 : 0, (await SendAsync(0x005F, body)).Body[0]);
            await player.FenceAsync(ct);
            return player.Frames.Skip(start).ToArray();
        }
        Assert.DoesNotContain(await ClaimAttachmentAsync(mail, 3037, accepted: true), IsNativeSnapshot);
        var claimFrames = await ClaimAttachmentAsync(mail, 10000104, accepted: true);
        var refreshed = Assert.Single(claimFrames, IsNativeSnapshot);
        Assert.True(reset.Body[..93].SequenceEqual(refreshed.Body[..93]));
        Assert.Equal(new[] { 100, 0, 0, 0, 0 }, BoxCounts(refreshed.Body[93..]));
        Assert.True(Array.FindIndex(claimFrames, frame => frame.Is(1, 0x005F))
            < Array.FindIndex(claimFrames, IsNativeSnapshot));
        Assert.DoesNotContain(await ClaimAttachmentAsync(mail, 10000104, accepted: false), IsNativeSnapshot);

        // Seven completed lines, plus one line missing only the quiz cell. The quiz crosses the real A21 threshold.
        var almostComplete = new byte[81];
        for (var i = 0; i < almostComplete.Length; i++)
            almostComplete[i] = i < 45 && i != 40 || i % 9 < 3 ? (byte)1 : (byte)0;
        await server.ExecuteSqlAsync($"UPDATE event_bingo_native SET marks=X'{Convert.ToHexString(almostComplete)}';", ct);
        var beforeCompletion = player.Frames.Count();
        await SendChatAsync(player, "!bingo claim", ct);
        await player.FenceAsync(ct);
        Assert.Contains(player.Frames.Skip(beforeCompletion), frame => IsNotice(frame, "集齐八条解密线后即可领取。"));
        Assert.Equal(0L, Assert.Single(await server.QueryAsync("SELECT claimed_through FROM event_bingo_native;", ct))[0]);

        beforeCompletion = player.Frames.Count();
        var finalQuiz = await SendAsync(0x0203, answer);
        Assert.Equal(1, finalQuiz.Body[0]);
        await player.FenceAsync(ct);
        var completion = player.Frames.Skip(beforeCompletion).ToArray();
        var (beforeMark, animation) = AssertCompletionPresentation(completion);
        Assert.Equal((byte)'0', beforeMark.Body[45]);
        Assert.Equal((byte)'1', animation.Body[45]);
        Assert.Contains(completion, frame => IsNotice(frame, "!bingo claim"));

        // A rapid click arriving after the eighth line must neither spend a box nor supersede the claim animation.
        var beforeExtraOpen = player.Frames.Count();
        Assert.Equal(0, (await SendAsync(0x034F, [0])).Body[0]);
        var boxStock = await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services,
            () => contents.FindCarriedItemsAsync(new(1), 10000104, ct)));
        var remaining = Assert.Single(boxStock!);
        Assert.Equal(100, remaining.Count);
        slot = A21InventoryLayout.ToGameSlot(remaining.BusinessSlot!.Value);
        BinaryPrimitives.WriteInt16LittleEndian(rightClick, (short)slot.Index);
        rightClick[2] = (byte)slot.Space;
        Assert.Equal(0, (await SendAsync(0x0204, rightClick)).Body[0]);
        await player.FenceAsync(ct);
        Assert.DoesNotContain(player.Frames.Skip(beforeExtraOpen),
            frame => IsNativeSnapshot(frame) || frame.Is(0, 0x01C6));
        Assert.Equal(100L, Assert.Single(await server.QueryAsync(
            "SELECT SUM(count) FROM item_slots WHERE owner_scope='character' AND owner_id=1 AND id=10000104;", ct))[0]);

        // Recover a fully marked legacy board without going backwards in storage or granting rewards early.
        var full = Enumerable.Repeat((byte)1, 81).ToArray();
        full[40] = 0; // Real client report: 16 lines from boxes; no central answer yet.
        await server.ExecuteSqlAsync($"UPDATE event_bingo_native SET marks=X'{Convert.ToHexString(full)}';", ct);
        var beforeRecovery = player.Frames.Count();
        await SendChatAsync(player, "!bingo", ct);
        await player.FenceAsync(ct);
        AssertPendingRecovery(player.Frames.Skip(beforeRecovery).ToArray());

        var lateDelivery = await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services,
            () => delivery.GrantByMailAsync(new(1), new(1), [new(10000105, 1)], "Late Bingo fixture", ct)));
        AssertPendingRecovery(await ClaimAttachmentAsync(Assert.Single(lateDelivery.MailIds), 10000105, accepted: true));
        var beforeLateQuiz = player.Frames.Count();
        Assert.Equal(0, (await SendAsync(0x0203, answer)).Body[0]);
        await player.FenceAsync(ct);
        Assert.DoesNotContain(player.Frames.Skip(beforeLateQuiz),
            frame => IsNativeSnapshot(frame) || frame.Is(0, 0x01C6));
        Assert.Equal(full, (byte[])Assert.Single(await server.QueryAsync("SELECT marks FROM event_bingo_native;", ct))[0]!);
        Assert.Equal(0L, Assert.Single(await server.QueryAsync("SELECT claimed_through FROM event_bingo_native;", ct))[0]);

        Assert.Equal(1, (await SendAsync(0x0202, [])).Body[0]);
        var claimed = await player.ReadUntilAsync(IsNativeSnapshot, ct);
        Assert.Equal(1, claimed.Body[92]);
        Assert.Equal(0, (await SendAsync(0x0202, [])).Body[0]);
        var beforeDuplicate = player.Frames.Count();
        await SendChatAsync(player, "!bingo claim", ct);
        await player.FenceAsync(ct);
        Assert.Contains(player.Frames.Skip(beforeDuplicate), frame => IsNotice(frame, "本轮数字解密奖励已领取。"));
        var afterClaim = player.Frames.Count();
        await SendChatAsync(player, "!bingo", ct);
        await player.FenceAsync(ct);
        Assert.DoesNotContain(player.Frames.Skip(afterClaim), frame => frame.Is(0, 0x01C6));
        Assert.Collection(await server.QueryAsync("""
            SELECT a.item_template_id, a.item_count, a.gold_amount
            FROM mailbox_messages m JOIN mailbox_attachments a USING(message_id)
            WHERE m.delivery_key LIKE 'bingo-native:%' ORDER BY m.message_id;
            """, ct),
            row => Assert.Equal(new object[] { 490002717L, 1L, 0L }, row),
            row => Assert.Equal(new object[] { 490002717L, 1L, 0L }, row),
            row => Assert.Equal(new object[] { 490002718L, 1L, 0L }, row),
            row => Assert.Equal(new object[] { 490002717L, 2L, 0L }, row),
            row => Assert.Equal(new object[] { 490002719L, 1L, 0L }, row),
            row => Assert.Equal(new object[] { 490002717L, 3L, 0L }, row),
            row => Assert.Equal(new object[] { 490002727L, 1L, 0L }, row),
            row => Assert.Equal(new object[] { 490002717L, 4L, 0L }, row),
            row => Assert.Equal(new object[] { 490002720L, 1L, 0L }, row));

        // Claim a material attachment from the actual reward mail and spend it at the event NPC.
        var coins = (long)Assert.Single(await server.QueryAsync("""
            SELECT m.message_id FROM mailbox_messages m JOIN mailbox_attachments a USING(message_id)
            WHERE m.delivery_key LIKE 'bingo-native:%' AND a.item_template_id=490002717 AND a.item_count=4;
            """, ct))[0]!;
        Assert.DoesNotContain(await ClaimAttachmentAsync(coins, 490002717, accepted: true), IsNativeSnapshot);
        var buy = new byte[16];
        BinaryPrimitives.WriteInt32LittleEndian(buy, 490002724); // Remi's Aid pack, two decryption coins.
        BinaryPrimitives.WriteInt32LittleEndian(buy.AsSpan(4), 1);
        BinaryPrimitives.WriteInt32LittleEndian(buy.AsSpan(8), 105);
        BinaryPrimitives.WriteInt32LittleEndian(buy.AsSpan(12), 3022);
        Assert.Equal(0, (await SendAsync(0x0015, buy)).Body[0]); // Not in Seria's room yet.
        var inside = new byte[16];
        inside[0] = 2;
        BinaryPrimitives.WriteInt16LittleEndian(inside.AsSpan(2), 450);
        BinaryPrimitives.WriteInt16LittleEndian(inside.AsSpan(4), 230);
        var beforeRoom = player.Frames.Count();
        await player.SendAsync(0x0024, inside, ct);
        await player.FenceAsync(ct);
        var towns = server.Services.GetRequiredService<ITownDefinitionSource>();
        AssertBingoNpcActions(player.Frames.Skip(beforeRoom), await HasStaticBingoNpcAsync(towns, 2, ct) ? [] : [2, 1]);
        Assert.Equal(1, (await SendAsync(0x0015, buy)).Body[0]);
        var grant = await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services,
            () => contents.FindCarriedItemsAsync(new(1), 490002724, ct)));
        Assert.Equal(1, Assert.Single(grant!).Count);
        var remainingCoins = await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services,
            () => contents.FindCarriedItemsAsync(new(1), 490002717, ct)));
        Assert.Equal(2, Assert.Single(remainingCoins!).Count);

        await SetAsync(new(id, 2, "disable"));
        calendar = await player.ReadUntilAsync(IsEventInfo, ct);
        Assert.False(HasBingoCalendar(calendar));
        Assert.True(calendar.Body.IndexOf(nativeEntry) < 0);
        Assert.Equal(0, (await SendAsync(0x034F, [0])).Body[0]);
        Assert.Equal(0, (await SendAsync(0x0015, buy)).Body[0]);
        Assert.Empty(await CubesAsync(dropContext));
    }

    private static bool IsNotice(WireFrame frame, string text) => frame.Is(0, 0x01F7)
        && frame.Body.IndexOf(Encoding.UTF8.GetBytes(text)) >= 0;

    private static void AssertPendingRecovery(WireFrame[] frames)
    {
        var (start, mark) = AssertCompletionPresentation(frames);
        Assert.All(start.Body[5..86].ToArray(), value => Assert.Equal((byte)'0', value));
        Assert.Equal(80, mark.Body[5..86].ToArray().Count(value => value == (byte)'1'));
        Assert.Equal((byte)'0', mark.Body[45]);
    }

    private static (WireFrame Start, WireFrame Completion) AssertCompletionPresentation(WireFrame[] frames)
    {
        var board = frames.Where(frame => IsNativeSnapshot(frame) || frame.Is(0, 0x01C6)).ToArray();
        Assert.Equal(4, board.Length);
        Assert.True(IsNativeSnapshot(board[0]));
        Assert.Equal(0, board[0].Body[92]);

        // A closed A21 window first opens on a mark notification, after it has installed the mark bits.
        // Its initial presentation must therefore see the pre-completion marks.
        Assert.True(board[1].Is(0, 0x01C6));
        Assert.Equal(0U, BinaryPrimitives.ReadUInt32LittleEndian(board[1].Body[^4..]));
        Assert.True(board[0].Body[1..86].SequenceEqual(board[1].Body[1..86]));

        Assert.True(IsNativeSnapshot(board[2]));
        Assert.True(board[0].Body.SequenceEqual(board[2].Body));
        Assert.True(board[3].Is(0, 0x01C6));
        Assert.Equal(1U, BinaryPrimitives.ReadUInt32LittleEndian(board[3].Body[^4..]));
        return (board[0], board[3]);
    }

    private static void AssertResetProgress(WireFrame snapshot, ushort clears, byte resets)
    {
        Assert.Equal(100, BinaryPrimitives.ReadUInt16LittleEndian(snapshot.Body[86..]));
        Assert.Equal(clears, BinaryPrimitives.ReadUInt16LittleEndian(snapshot.Body[88..]));
        Assert.Equal(resets, snapshot.Body[90]);
    }

    private static bool IsNativeSnapshot(WireFrame frame) => frame.Is(0, 0x01C5)
        && frame.Body.Length == 103 && BinaryPrimitives.ReadUInt32LittleEndian(frame.Body[1..]) == 81;

    private static int[] BoxCounts(ReadOnlySpan<byte> body)
    {
        var result = new int[5];
        for (var i = 0; i < result.Length; i++)
            result[i] = BinaryPrimitives.ReadUInt16LittleEndian(body[(i * 2)..]);
        return result;
    }

    private static void AssertMark(WireFrame mark, int band, byte[] board)
    {
        Assert.Equal(90, mark.Body.Length);
        var drawn = mark.Body[0];
        Assert.InRange(drawn, band * 10 + 1, band * 10 + 10);
        Assert.Equal(81U, BinaryPrimitives.ReadUInt32LittleEndian(mark.Body[1..]));
        for (var i = 0; i < board.Length; i++)
            Assert.Equal(board[i] == drawn ? (byte)'1' : (byte)'0', mark.Body[5 + 80 - i]);
    }

    private static async Task SettleAsync(CharacterizationHost server, WireClient player, DateTimeOffset now,
        bool practice, CancellationToken ct, RolledDrop? drop = null)
    {
        var runs = server.Services.GetRequiredService<IDungeonRunEntryDomainService>();
        var settlement = server.Services.GetRequiredService<IDungeonRunSettlementDomainService>();
        var departure = server.Services.GetRequiredService<IDungeonRunDepartureDomainService>();
        var character = new CharacterId(1);
        var cell = new MazeCell(0, 0);
        var layout = new DungeonLayout(3, 0, 1, 1, cell, cell, 4801, 9,
            new Dictionary<MazeCell, DungeonCellDefinition> { [cell] = DungeonCellDefinition.Fixed(4801) }, BasisLevel: 55)
        { IsPractice = practice };
        var runId = DungeonRunId.New();
        var actor = drop is { } cube
            ? new DungeonCellActorState(1, new(1, 55, 3), false, false, [cube])
            : null;
        await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, () =>
            ValueTask.FromResult(runs.PreparePartyEntry([new(new(1), character, 0, true)], layout, 0,
                new DungeonCellSeed(cell, 4801, 1, actor is null ? [] : [actor], []), runId, now))));
        if (actor is null)
        {
            await TestGameplay.RunAsync(server.Services, () =>
            {
                Assert.NotNull(settlement.TryOpenClear(character, runId, 0));
                return Task.CompletedTask;
            });
        }
        else
        {
            var selected = server.Services.GetRequiredService<ISelectedSessionDomainService>().FindByCharacter(character);
            Assert.NotNull(selected);
            await TestGameplay.RunAsync(server.Services, () =>
            {
                server.Services.GetRequiredService<DungeonRunDeliveryRegistry>().Register(runId, [selected]);
                return Task.CompletedTask;
            });
            await player.SendAsync(0x0025, new byte[8], ct);
            await player.FenceAsync(ct);
            var death = new byte[62];
            BinaryPrimitives.WriteUInt32LittleEndian(death, actor.Sequence);
            BinaryPrimitives.WriteUInt16LittleEndian(death.AsSpan(4), player.WireUserId);
            await player.SendAsync(0x0027, death, ct);
            await player.FenceAsync(ct);
            var floor = Assert.Single(settlement.Find(character)!.CurrentCellState.GroundItems,
                item => item.ItemId == drop!.Value.ItemId);
            var pickup = new byte[2];
            BinaryPrimitives.WriteUInt16LittleEndian(pickup, floor.Number);
            await player.SendAsync(0x002B, pickup, ct);
            Assert.Equal(1, (await player.ReadUntilAsync(frame => frame.Is(1, 0x002B), ct)).Body[0]);
        }
        var result = Convert.FromHexString("0000000101000000000032320200000001000000000000002E6E0000302000002E6E0000483D0000090000000000000000EA8508F3");
        await player.SendAsync(0x002E, result, ct);
        await player.ReadUntilAsync(frame => frame.Is(0, 0x0023), ct);
        await player.FenceAsync(ct);
        Assert.True(settlement.Find(character)?.IsSettled);
        await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, () => departure.EndRunAsync(runId)));
    }

    private static async Task<string> ChatAsync(WireClient client, string text, CancellationToken ct)
    {
        await SendChatAsync(client, text, ct);
        var frame = await client.ReadUntilAsync(IsBingoLine, ct);
        Assert.Equal(frame.Body.Length - 5, BinaryPrimitives.ReadInt32LittleEndian(frame.Body[1..]));
        return Encoding.UTF8.GetString(frame.Body[5..]);
    }

    private static Task SendChatAsync(WireClient client, string text, CancellationToken ct, ushort? replay = null) =>
        client.SendAsync(0x0011, [3, 0, 0, 0, 0, 0, 0, .. WireClient.DStrings(text)], ct, replaySequence: replay);

    private static bool IsBingoLine(WireFrame frame) =>
        frame.Is(0x00, 0x01F7) && frame.Body.Length >= 12 && frame.Body[0] == 2 && frame.Body[5..].StartsWith("[Bingo]"u8);

    private sealed class BingoClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = CharacterizationHost.Now;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
