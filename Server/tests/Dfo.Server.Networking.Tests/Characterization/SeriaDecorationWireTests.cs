using System.Buffers.Binary;
using System.Text;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Events;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Networking.Tests.Characterization;

[Collection(CharacterizationCollection.Name)]
public sealed class SeriaDecorationWireTests
{
    [PvfFact]
    public async Task Daily_mail_native_use_and_chat_fallback_complete_and_restore_one_character_season()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var clock = new DecorationClock();
        await using var server = await CharacterizationHost.StartAsync(new()
        {
            Clock = clock,
            Settings = new Dictionary<string, string?> { ["SeriaDecoration:DailyMaterials"] = "3" },
        }, ct);
        var events = server.Services.GetRequiredService<IEventManagementDomainService>();
        var id = SeriaDecorationEvent.EventId;

        async Task Change(EventChange change) => await TestGameplay.RunAsync(server.Services,
            () => TestUseCase.RunAsync(server.Services, () => events.ChangeAsync(change, "wire-test", clock.GetUtcNow(), ct)));
        EventChange Schedule(long revision, string action) => new(id, revision, action,
            "Seria decoration", "Decoration", "Use !deco", "", "",
            clock.GetUtcNow().AddMinutes(-1), clock.GetUtcNow().AddDays(4));

        using (var client = await server.EnterWorldAsync("seria", "seria-wire", "SeriaWire", ct,
            () => server.ExecuteSqlAsync("UPDATE characters SET tutorial_completed=1 WHERE character_id=1;", ct)))
        {
            Assert.DoesNotContain(client.Frames, frame => frame.Is(0, 0x01C4));
            Assert.Contains("未开放", Notice(await Chat(client, "!deco daily", ct)));
            await Change(Schedule(0, "configure"));
            await Change(new(id, 1, "enable"));
            Assert.Contains("0/9", Notice(await Chat(client, "!deco", ct)));

            for (var day = 0; day < 3; day++)
            {
                if (day > 0) clock.AdvanceDay();
                Assert.Contains("×3", Notice(await Chat(client, "!deco daily", ct)));
                Assert.DoesNotContain("已寄出", Notice(await Chat(client, "!deco daily", ct)));
                var attachment = Assert.Single(await server.QueryAsync("""
                    SELECT attachment_id,item_count,expire_time FROM mailbox_attachments
                    WHERE item_template_id=10000075 AND claimed_flag=0;
                    """, ct));
                Assert.Equal(3L, attachment[1]);
                Assert.Equal(CharacterizationHost.Now.AddDays(4).ToUnixTimeSeconds(), attachment[2]);
                await Claim(client, (long)attachment[0]!, ct);
                var slotRow = Assert.Single(await server.QueryAsync("""
                    SELECT slot_index,count FROM item_slots WHERE owner_scope='character' AND owner_id=1 AND id=10000075;
                    """, ct));
                Assert.Equal(3L, slotRow[1]);
                var slot = checked((ushort)(long)slotRow[0]!);

                if (day == 0)
                {
                    Assert.Equal((byte)0, Ack(await Request(client, 0x0201, [0], ct))[0]);
                    Assert.Equal((byte)0, Ack(await Request(client, 0x0201, U16(9), ct))[0]);
                    Assert.Contains("0/9", Notice(await Chat(client, "!deco", ct)));
                }

                var sequence = checked((ushort)(client.LastOutboundSequence + 1));
                var first = await Request(client, 0x0201, U16(slot), ct);
                Assert.Equal(new byte[] { 1, (byte)slot, (byte)(slot >> 8), (byte)(day * 3 + 1), 0 }, Ack(first));
                AssertStage(first, day * 3 + 1);
                _ = await Request(client, 0x0201, U16(slot), ct, sequence);
                Assert.Equal(2L, Assert.Single(await server.QueryAsync(
                    "SELECT count FROM item_slots WHERE owner_scope='character' AND owner_id=1 AND id=10000075;", ct))[0]);
                var second = await Chat(client, $"!deco use {day * 3 + 1}", ct);
                AssertStage(second, day * 3 + 2);
                Assert.Contains("重新确认", Notice(await Chat(client, $"!deco use {day * 3 + 1}", ct)));
                var last = await Request(client, 0x0201, U16(slot), ct);
                AssertStage(last, day * 3 + 3);
                Assert.Empty(await server.QueryAsync("SELECT 1 FROM item_slots WHERE owner_scope='character' AND owner_id=1 AND id=10000075;", ct));
            }

            Assert.Equal(new byte[] { 0, 20 }, Ack(await Request(client, 0x0201, U16(121), ct)));
            var reward = Assert.Single(await server.QueryAsync("SELECT attachment_id,gold_amount FROM mailbox_attachments WHERE gold_amount=10000;", ct));
            await Claim(client, (long)reward[0]!, ct);
            Assert.Equal(1L, Assert.Single(await server.QueryAsync("SELECT claimed_flag FROM mailbox_attachments WHERE gold_amount=10000;", ct))[0]);
            await Request(client, 0x0007, [], ct);
        }

        var (account, ticket) = await server.IssueTicketAsync("seria-wire", ct);
        using (var reconnect = await server.ConnectAsync("seria-reconnect", ct))
        {
            await reconnect.LoginAsync(account, ticket, ct);
            await reconnect.SelectCharacterAsync(ct);
            AssertStage(reconnect.Frames, 9);
            await reconnect.MoveToSharedAreaAsync(ct);
            Assert.Contains("请在赛丽亚房间", Notice(await Chat(reconnect, "!deco daily", ct)));
            var room = await Request(reconnect, 0x0024, Convert.FromHexString("01003E07FF00050100000000000000"), ct);
            AssertStage(room, 9);
            await Request(reconnect, 0x0007, [], ct);
        }

        var (altAccount, altTicket) = await server.IssueTicketAsync("seria-wire", ct);
        using (var other = await server.ConnectAsync("seria-alt", ct))
        {
            await other.LoginAsync(altAccount, altTicket, ct);
            await other.CreateCharacterAsync("SeriaAlt", ct);
            await server.ExecuteSqlAsync("UPDATE characters SET tutorial_completed=1 WHERE character_id=2;", ct);
            await other.SelectCharacterAsync(ct, 1);
            AssertStage(other.Frames, 0);
            Assert.Contains("0/9", Notice(await Chat(other, "!deco", ct)));
            Assert.Contains("×3", Notice(await Chat(other, "!deco daily", ct)));
            await Change(new(id, 2, "disable"));
            Assert.Contains("未开放", Notice(await Chat(other, "!deco daily", ct)));
            await Request(other, 0x0007, [], ct);
        }

        var (closedAccount, closedTicket) = await server.IssueTicketAsync("seria-wire", ct);
        using var closed = await server.ConnectAsync("seria-closed", ct);
        await closed.LoginAsync(closedAccount, closedTicket, ct);
        await closed.SelectCharacterAsync(ct);
        AssertStage(closed.Frames, 0);
        Assert.Equal(9L, Assert.Single(await server.QueryAsync("SELECT stage FROM event_seria_decoration WHERE character_id=1;", ct))[0]);

        await Change(Schedule(3, "new-season"));
        await Change(new(id, 4, "enable"));
        Assert.Contains("0/9", Notice(await Chat(closed, "!deco", ct)));
        Assert.Contains("×3", Notice(await Chat(closed, "!deco daily", ct)));
        Assert.Single(await server.QueryAsync("SELECT 1 FROM mailbox_attachments WHERE gold_amount=10000;", ct));
    }

    [PvfFact]
    public async Task Stage_follows_room_and_activity_visibility_and_old_material_cannot_start_a_new_season()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var now = CharacterizationHost.Now;
        await using var server = await CharacterizationHost.StartAsync(new()
        {
            Settings = new Dictionary<string, string?> { ["SeriaDecoration:DailyMaterials"] = "2" },
        }, ct);
        var manager = server.Services.GetRequiredService<IEventManagementDomainService>();
        var facts = server.Services.GetRequiredService<IEventService>();
        const int id = SeriaDecorationEvent.EventId;
        EventChange Schedule(long revision, string action, int days) => new(id, revision, action,
            "Seria decoration", "Decoration", "Use !deco", "", "", now.AddMinutes(-1), now.AddDays(days));
        Task Change(EventChange change) => TestGameplay.RunAsync(server.Services,
            () => TestUseCase.RunAsync(server.Services, async () =>
            {
                var result = await manager.ChangeAsync(change, "wire-test", now, ct);
                await facts.EnqueueAsync(new ManagedEventConfigurationChanged(id, change.ExpectedRevision + 1), ct);
                return result;
            }));

        await Change(Schedule(0, "configure", 4));
        using var player = await server.EnterWorldAsync("seria-room", "seria-room-wire", "SeriaRoom", ct,
            () => server.ExecuteSqlAsync("UPDATE characters SET tutorial_completed=1 WHERE character_id=1;", ct));
        AssertStage(player.Frames, 0);
        await Refresh(new(id, 1, "enable"), 0);
        Assert.Contains("×2", Notice(await Chat(player, "!deco daily", ct)));
        var old = Assert.Single(await server.QueryAsync(
            "SELECT attachment_id FROM mailbox_attachments WHERE item_template_id=10000075;", ct));
        await Claim(player, (long)old[0]!, ct);
        AssertStage(await Chat(player, "!deco use 0", ct), 1);
        await Refresh(new(id, 2, "disable"), 0);
        await Refresh(new(id, 3, "enable"), 1);
        var outside = player.Frames.Count();
        await player.MoveToSharedAreaAsync(ct);
        Assert.DoesNotContain(player.Frames.Skip(outside), frame => frame.Is(0, 0x01C4));
        AssertStage(await Request(player, 0x0024, Convert.FromHexString("01003E07FF00050100000000000000"), ct), 1);

        await Refresh(Schedule(4, "new-season", 6), 0);
        await Refresh(new(id, 5, "enable"), 0);
        Assert.Contains("×2", Notice(await Chat(player, "!deco daily", ct)));
        Assert.Contains("本期材料不足", Notice(await Chat(player, "!deco use 0", ct)));
        var fresh = Assert.Single(await server.QueryAsync("""
            SELECT attachment_id FROM mailbox_attachments WHERE item_template_id=10000075 AND claimed_flag=0;
            """, ct));
        await Claim(player, (long)fresh[0]!, ct);
        AssertStage(await Chat(player, "!deco use 0", ct), 1);

        async Task Refresh(EventChange change, int expected)
        {
            var from = player.Frames.Count();
            await Change(change);
            await player.ReadUntilAsync(frame => frame.Is(0, 0x01C4), ct);
            await player.FenceAsync(ct);
            var frames = player.Frames.Skip(from).ToArray();
            AssertStage(frames, expected);
            Assert.DoesNotContain(frames, frame => frame.Is(0, 0x027F) && frame.Body.IndexOf("[npc]20206 "u8) >= 0);
        }
    }

    private static byte[] U16(ushort value)
    {
        var bytes = new byte[2];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes, value);
        return bytes;
    }

    private static byte[] Ack(IEnumerable<WireFrame> frames) =>
        Assert.Single(frames, frame => frame.Is(1, 0x0201)).Body.ToArray();

    private static void AssertStage(IEnumerable<WireFrame> frames, int stage) =>
        Assert.Contains(frames, frame => frame.Is(0, 0x01C4) && frame.Body.SequenceEqual(U16((ushort)stage)));

    private static string Notice(IEnumerable<WireFrame> frames) =>
        Encoding.UTF8.GetString(Assert.Single(frames, frame => frame.Is(0, 0x01F7)).Body[5..]);

    private static Task<WireFrame[]> Chat(WireClient client, string line, CancellationToken ct)
    {
        var text = Encoding.ASCII.GetBytes(line);
        var body = new byte[11 + text.Length];
        body[0] = 3;
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(7), text.Length);
        text.CopyTo(body.AsSpan(11));
        return Request(client, 0x0011, body, ct);
    }

    private static async Task Claim(WireClient client, long attachment, CancellationToken ct)
    {
        var body = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(body, checked(0x40000000u + (uint)attachment));
        Assert.Equal((byte)1, Assert.Single(await Request(client, 0x005F, body, ct), frame => frame.Is(1, 0x005F)).Body[0]);
    }

    private static async Task<WireFrame[]> Request(WireClient client, ushort type, byte[] body, CancellationToken ct, ushort? sequence = null)
    {
        var skip = client.Frames.Count();
        await client.SendAsync(type, body, ct, sequence);
        await client.FenceAsync(ct);
        return client.Frames.Skip(skip).ToArray();
    }

    private sealed class DecorationClock : TimeProvider
    {
        private int days;
        public override DateTimeOffset GetUtcNow() => CharacterizationHost.Now.AddDays(Volatile.Read(ref days));
        public void AdvanceDay() => Interlocked.Increment(ref days);
    }
}
