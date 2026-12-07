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
    public async Task Daily_login_mail_and_nine_item_uses_award_both_cake_hats_once()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var clock = new DecorationClock();
        await using var server = await CharacterizationHost.StartAsync(new() { Clock = clock }, ct);
        var events = server.Services.GetRequiredService<IEventManagementDomainService>();
        var id = SeriaDecorationEvent.EventId;
        var endsAt = clock.GetUtcNow().AddDays(12);

        Task Change(EventChange change) => TestGameplay.RunAsync(server.Services,
            () => TestUseCase.RunAsync(server.Services, () => events.ChangeAsync(change, "wire-test", clock.GetUtcNow(), ct)));

        using var client = await server.EnterWorldAsync("seria", "seria-wire", "SeriaWire", ct,
            () => server.ExecuteSqlAsync("UPDATE characters SET tutorial_completed=1 WHERE character_id=1;", ct));
        Assert.DoesNotContain(client.Frames, frame => frame.Is(0, 0x01C4));
        Assert.Contains("未开放", Notice(await Chat(client, "!deco", ct)));
        Assert.Empty(await Materials(server, ct));
        await Change(new(id, 0, "configure", "Seria decoration", "Decoration", "", "", "",
            clock.GetUtcNow().AddMinutes(-1), endsAt));
        await Change(new(id, 1, "enable"));
        Assert.Empty(await Materials(server, ct));

        for (var day = 0; day < 9; day++)
        {
            if (day > 0) clock.AdvanceDay();
            await SelectAgain(client, ct);
            var attachment = Assert.Single(await Materials(server, ct));
            Assert.Equal(1L, attachment[1]);
            Assert.Equal(endsAt.ToUnixTimeSeconds(), attachment[2]);
            if (day == 0)
            {
                await SelectAgain(client, ct);
                Assert.Equal(attachment[0], Assert.Single(await Materials(server, ct))[0]);
                Assert.Equal((byte)0, Ack(await Request(client, 0x0201, [0], ct))[0]);
                Assert.Equal((byte)0, Ack(await Request(client, 0x0201, U16(9), ct))[0]);
            }
            await Claim(client, (long)attachment[0]!, ct);
            var slotRow = Assert.Single(await server.QueryAsync("""
                SELECT slot_index,count FROM item_slots WHERE owner_scope='character' AND owner_id=1 AND id=10000075;
                """, ct));
            Assert.Equal(1L, slotRow[1]);
            var slot = checked((ushort)(long)slotRow[0]!);

            if (day == 1)
            {
                var frames = await Chat(client, "!deco use 1", ct);
                AssertStage(frames, 2);
                Assert.DoesNotContain(frames, frame => frame.Is(0, 0x01F7));
                Assert.Contains("重新确认", Notice(await Chat(client, "!deco use 1", ct)));
            }
            else
            {
                var sequence = checked((ushort)(client.LastOutboundSequence + 1));
                var frames = await Request(client, 0x0201, U16(slot), ct);
                Assert.Equal(new byte[] { 1, (byte)slot, (byte)(slot >> 8), (byte)(day + 1), 0 }, Ack(frames));
                AssertStage(frames, day + 1);
                Assert.DoesNotContain(frames, frame => frame.Is(0, 0x01F7));
                if (day is 0 or 8) _ = await Request(client, 0x0201, U16(slot), ct, sequence);
            }
            Assert.Empty(await server.QueryAsync("SELECT 1 FROM item_slots WHERE owner_scope='character' AND owner_id=1 AND id=10000075;", ct));
        }

        var rewards = await server.QueryAsync("""
            SELECT a.attachment_id,a.message_id,a.item_template_id,i.avatar_expire_date
            FROM mailbox_attachments a JOIN items i ON i.item_uid=a.source_item_uid
            WHERE a.item_template_id IN (101550614,101550616) ORDER BY a.item_template_id;
            """, ct);
        Assert.Equal(2, rewards.Count);
        Assert.Equal(rewards[0][1], rewards[1][1]);
        Assert.Equal(101550614L, rewards[0][2]);
        Assert.Equal(clock.GetUtcNow().AddDays(7).ToUnixTimeSeconds(), rewards[0][3]);
        Assert.Equal(101550616L, rewards[1][2]);
        Assert.Equal(0L, rewards[1][3]);
        foreach (var reward in rewards) await Claim(client, (long)reward[0]!, ct);
        Assert.Equal(2L, Assert.Single(await server.QueryAsync("""
            SELECT COUNT(*) FROM mailbox_attachments WHERE item_template_id IN (101550614,101550616) AND claimed_flag=1;
            """, ct))[0]);
        Assert.Empty(await server.QueryAsync("SELECT 1 FROM mailbox_attachments WHERE gold_amount=10000;", ct));

        clock.AdvanceDay();
        var from = client.Frames.Count();
        await SelectAgain(client, ct);
        AssertStage(client.Frames.Skip(from), 9);
        Assert.Single(await Materials(server, ct));
        Assert.Equal(new byte[] { 0, 20 }, Ack(await Request(client, 0x0201, U16(121), ct)));
        await Request(client, 0x0007, [], ct);
        await client.CreateCharacterAsync("SeriaAlt", ct);
        await server.ExecuteSqlAsync("UPDATE characters SET tutorial_completed=1 WHERE character_id=2;", ct);
        await client.SelectCharacterAsync(ct, 1);
        Assert.Contains("0/9", Notice(await Chat(client, "!deco", ct)));
        Assert.Equal(2, (await Materials(server, ct)).Count);

        clock.AdvanceDays(4);
        await SelectAgain(client, ct);
        Assert.Equal(2, (await Materials(server, ct)).Count);
        Assert.Contains("未开放", Notice(await Chat(client, "!deco", ct)));
    }

    [PvfFact]
    public async Task Reenable_clears_records_and_returns_open_room_to_stage_zero()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var clock = new DecorationClock();
        var now = clock.GetUtcNow();
        await using var server = await CharacterizationHost.StartAsync(new() { Clock = clock }, ct);
        var manager = server.Services.GetRequiredService<IEventManagementDomainService>();
        var facts = server.Services.GetRequiredService<IEventService>();
        const int id = SeriaDecorationEvent.EventId;
        Task Change(EventChange change) => TestGameplay.RunAsync(server.Services,
            () => TestUseCase.RunAsync(server.Services, async () =>
            {
                var result = await manager.ChangeAsync(change, "wire-test", clock.GetUtcNow(), ct);
                await facts.EnqueueAsync(new ManagedEventConfigurationChanged(id, change.ExpectedRevision + 1), ct);
                return result;
            }));

        await Change(new(id, 0, "configure", "Seria decoration", "Decoration", "", "", "", now.AddMinutes(-1), now.AddDays(4)));
        using var player = await server.EnterWorldAsync("seria-room", "seria-room-wire", "SeriaRoom", ct,
            () => server.ExecuteSqlAsync("UPDATE characters SET tutorial_completed=1 WHERE character_id=1;", ct));
        AssertStage(player.Frames, 0);
        await Refresh(new(id, 1, "enable"), 0);
        await SelectAgain(player, ct);
        await Claim(player, (long)Assert.Single(await Materials(server, ct))[0]!, ct);
        AssertStage(await Chat(player, "!deco use 0", ct), 1);

        clock.AdvanceDay();
        await SelectAgain(player, ct);
        await Claim(player, (long)Assert.Single(await Materials(server, ct))[0]!, ct);
        var outside = player.Frames.Count();
        await player.MoveToSharedAreaAsync(ct);
        Assert.DoesNotContain(player.Frames.Skip(outside), frame => frame.Is(0, 0x01C4));
        Assert.Contains("请在赛丽亚房间", Notice(await Chat(player, "!deco", ct)));
        AssertStage(await Request(player, 0x0024, Convert.FromHexString("01003E07FF00050100000000000000"), ct), 1);

        var oldSeason = Assert.Single(await server.QueryAsync("SELECT season_id FROM event_seria_decoration;", ct))[0];
        await Assert.ThrowsAsync<ArgumentException>(() => Change(new(id, 2, "enable")));
        Assert.Equal(oldSeason, Assert.Single(await server.QueryAsync("SELECT season_id FROM event_seria_decoration;", ct))[0]);
        await Refresh(new(id, 2, "disable"), 0);
        await SelectAgain(player, ct);
        Assert.Empty(await Materials(server, ct));
        await Refresh(new(id, 3, "enable"), 0);
        Assert.Empty(await server.QueryAsync("SELECT season_id FROM event_seria_decoration;", ct));
        await SelectAgain(player, ct);
        Assert.NotEqual(oldSeason, Assert.Single(await server.QueryAsync("SELECT season_id FROM event_seria_decoration;", ct))[0]);
        Assert.Contains("本期材料不足", Notice(await Chat(player, "!deco use 0", ct)));
        await Claim(player, (long)Assert.Single(await Materials(server, ct))[0]!, ct);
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

    private static Task<IReadOnlyList<object?[]>> Materials(CharacterizationHost server, CancellationToken ct) => server.QueryAsync("""
        SELECT attachment_id,item_count,expire_time FROM mailbox_attachments
        WHERE item_template_id=10000075 AND claimed_flag=0;
        """, ct);

    private static async Task SelectAgain(WireClient client, CancellationToken ct)
    {
        await Request(client, 0x0007, [], ct);
        await client.SelectCharacterAsync(ct);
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
        public void AdvanceDay() => AdvanceDays(1);
        public void AdvanceDays(int count) => Interlocked.Add(ref days, count);
    }
}
