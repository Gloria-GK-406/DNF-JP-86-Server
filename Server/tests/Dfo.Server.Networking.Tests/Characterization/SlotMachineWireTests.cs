using System.Buffers.Binary;
using System.Text;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.Events;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Networking.Tests.Characterization;

[Collection(CharacterizationCollection.Name)]
public sealed class SlotMachineWireTests
{
    [PvfFact]
    public async Task Chat_and_native_rounds_share_account_quota_and_pay_only_once()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var clock = new SlotClock();
        await using var server = await CharacterizationHost.StartAsync(new() { Clock = clock }, ct);
        using var player = await server.EnterWorldAsync("slot-player", "slot", "SlotPlayer", ct);
        await player.MoveToSharedAreaAsync(ct);

        Assert.Contains("closed", await ChatAsync(player, "!slot", ct));
        await SetEnabledAsync(server, clock.Now, ct);
        Assert.Contains("3/3", await ChatAsync(player, "!slot", ct));
        Assert.Equal(new byte[] { 0, 2 }, await NativeAsync(player, 0x02AA, ct));
        Assert.Equal(new byte[] { 1 }, await NativeAsync(player, 0x02A9, ct));
        Assert.Contains("ready", await ChatAsync(player, "!slot start", ct));
        Assert.Empty(await RewardsAsync(server, ct));

        var (mid, ticket) = await server.IssueTicketAsync("slot", ct);
        using var next = await server.ConnectAsync("slot-second", ct);
        await next.LoginAsync(mid, ticket, ct);
        await next.CreateCharacterAsync("SlotSecond", ct);
        await next.SelectCharacterAsync(ct, rosterIndex: 1);
        var state = Assert.Single(next.Frames, frame => frame.Is(0, 0x03F6));
        Assert.Equal(3, BinaryPrimitives.ReadUInt16LittleEndian(state.Body));
        await next.MoveToSharedAreaAsync(ct);
        Assert.Contains("ready", await ChatAsync(next, "!slot", ct));
        await VerifyFailedMailKeepsPendingRoundAsync(server, next, ct);

        var settled = await NativeAsync(next, 0x02AA, ct);
        Assert.Equal(17, settled.Length);
        Assert.Equal(1, settled[0]);
        Assert.Equal(2, BinaryPrimitives.ReadUInt16LittleEndian(settled.AsSpan(1)));
        Assert.Equal(1, settled[3]);
        Assert.Equal(3, settled[13]);
        Assert.All(settled[14..], reel => Assert.InRange(reel, (byte)0, (byte)5));
        var reward = Assert.Single(await RewardsAsync(server, ct));
        Assert.Equal(2L, reward[0]);
        Assert.Equal((long)BinaryPrimitives.ReadInt32LittleEndian(settled.AsSpan(7)), reward[1]);
        Assert.Equal(new byte[] { 0, 2 }, await NativeAsync(next, 0x02AA, ct));
        Assert.Contains("Start a round", await ChatAsync(next, "!slot stop", ct));
        Assert.Single(await RewardsAsync(server, ct));

        for (var i = 0; i < 2; i++)
        {
            Assert.Contains("ready", await ChatAsync(next, "!slot start", ct));
            Assert.Contains("mail", await ChatAsync(next, "!slot stop", ct));
        }
        Assert.Contains("No rounds", await ChatAsync(next, "!slot start", ct));
        Assert.Equal(3, (await RewardsAsync(server, ct)).Count);

        clock.Now = clock.Now.AddDays(2);
        Assert.Contains("5/5", await ChatAsync(next, "!slot", ct));
        Assert.Contains("ready", await ChatAsync(next, "!slot start", ct));
        clock.Now = clock.Now.AddDays(1);
        Assert.Contains("Start a round", await ChatAsync(next, "!slot stop", ct));
        Assert.Equal(3, (await RewardsAsync(server, ct)).Count);
        await SetEnabledAsync(server, clock.Now, ct, enabled: false);
        Assert.Contains("closed", await ChatAsync(next, "!slot", ct));

        var attachment = Assert.Single(await server.QueryAsync("""
            SELECT attachment_id,item_template_id,item_count FROM mailbox_attachments
            WHERE item_template_id IS NOT NULL ORDER BY attachment_id LIMIT 1;
            """, ct));
        var claim = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(claim, checked(0x40000000u + (uint)(long)attachment[0]!));
        await next.SendAsync(0x005F, claim, ct);
        var claimAck = await next.ReadUntilAsync(frame => frame.Is(1, 0x005F), ct);
        Assert.Equal(1, claimAck.Body[0]);
        var inventory = Assert.Single(await server.QueryAsync($"""
            SELECT SUM(count) FROM item_slots
            WHERE owner_scope='character' AND owner_id=2 AND kind='template' AND id={(long)attachment[1]!};
            """, ct));
        Assert.Equal((long)attachment[2]!, inventory[0]);
    }

    private static async Task VerifyFailedMailKeepsPendingRoundAsync(CharacterizationHost server, WireClient player,
        CancellationToken ct)
    {
        const string progress = "SELECT settled,pending_reels FROM event_slot_machine_day;";
        var before = Assert.Single(await server.QueryAsync(progress, ct));
        await server.ExecuteSqlAsync("""
            CREATE TRIGGER test_slot_reject_mail BEFORE INSERT ON mailbox_messages
            BEGIN SELECT RAISE(ABORT, 'slot mail test failure'); END;
            """, ct);
        var sessions = server.Services.GetRequiredService<ISelectedSessionDomainService>();
        var session = Assert.IsType<Dfo.Server.Data.World.SelectedSessionIdentity>(sessions.FindByWireUserId(player.WireUserId));
        var game = server.Services.GetRequiredService<ISlotMachineDomainService>();
        var exception = await Assert.ThrowsAnyAsync<Exception>(() => TestGameplay.RunAsync(server.Services,
            () => TestUseCase.RunAsync(server.Services, () => game.PlayAsync(session, SlotMachineAction.Stop, ct))));
        Assert.Contains("slot mail test failure", exception.ToString());
        Assert.Empty(await RewardsAsync(server, ct));
        Assert.Equal(before, Assert.Single(await server.QueryAsync(progress, ct)));
        await server.ExecuteSqlAsync("DROP TRIGGER test_slot_reject_mail;", ct);
    }

    private static Task<IReadOnlyList<object?[]>> RewardsAsync(CharacterizationHost server, CancellationToken ct) =>
        server.QueryAsync("""
            SELECT m.receiver_character_id, a.item_template_id, a.item_count
            FROM mailbox_messages m JOIN mailbox_attachments a USING(message_id)
            WHERE m.delivery_key LIKE 'slot-machine:%' ORDER BY m.message_id;
            """, ct);

    private static async Task SetEnabledAsync(CharacterizationHost server, DateTimeOffset now, CancellationToken ct,
        bool enabled = true)
    {
        var events = server.Services.GetRequiredService<IEventManagementDomainService>();
        await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, async () =>
        {
            if (!enabled)
            {
                await events.ChangeAsync(new EventChange(184, 2, "disable"), "fixture", now, ct);
                return;
            }
            await events.ChangeAsync(new EventChange(184, 0, "configure", "Slot", "Slot", "", "", "",
                now.AddHours(-1), now.AddDays(7)), "fixture", now, ct);
            await events.ChangeAsync(new EventChange(184, 1, "enable"), "fixture", now, ct);
        }));
    }

    private static async Task<byte[]> NativeAsync(WireClient client, ushort type, CancellationToken ct)
    {
        await client.SendAsync(type, [], ct);
        return (await client.ReadUntilAsync(frame => frame.Is(1, type), ct)).Body.ToArray();
    }

    private static async Task<string> ChatAsync(WireClient client, string text, CancellationToken ct)
    {
        await client.SendAsync(0x0011, [3, 0, 0, 0, 0, 0, 0, .. WireClient.DStrings(text)], ct);
        var frame = await client.ReadUntilAsync(frame => frame.Is(0, 0x000C) && frame.Body.Length >= 8
            && (frame.Body[8..].StartsWith("[Slot]"u8) || frame.Body[8..].StartsWith("!slot"u8)), ct);
        return Encoding.ASCII.GetString(frame.Body[8..]);
    }

    private sealed class SlotClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = CharacterizationHost.Now;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
