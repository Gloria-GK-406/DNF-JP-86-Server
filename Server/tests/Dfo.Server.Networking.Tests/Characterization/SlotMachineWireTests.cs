using System.Buffers.Binary;
using Dfo.Server.Abstractions.DomainEvents;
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
    public async Task Seria_room_refresh_replaces_npc_only_while_activity_is_open()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var now = DateTimeOffset.UtcNow;
        await using var server = await CharacterizationHost.StartAsync(new()
        {
            Clock = TimeProvider.System,
            Settings = new Dictionary<string, string?> { ["SlotMachine:EnableTownNpc"] = "true" },
        }, ct);
        var events = server.Services.GetRequiredService<IEventManagementDomainService>();
        var domainEvents = server.Services.GetRequiredService<IEventService>();
        long revision = 0;
        Task SetAsync(EventChange change) => TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, async () =>
        {
            var result = await events.ChangeAsync(change, "slot-npc-test", now, ct);
            revision = result.Entries.Single(entry => entry.EventId == 184).Revision;
            await domainEvents.EnqueueAsync(new ManagedEventConfigurationChanged(184, revision), ct);
        }));
        await SetAsync(new(184, revision, "configure", "Slot", "Slot", "", "", "", now.AddDays(-1), now.AddDays(1)));
        using var player = await server.EnterWorldAsync("slot-npc", "slot-npc", "SlotNpc", ct,
            () => server.ExecuteSqlAsync("UPDATE characters SET level=30,exp=50000000,tutorial_completed=1;", ct));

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
        await player.SendAsync(0x0024, inside, ct);

        Assert.Equal(2, (await player.ReadUntilAsync(IsSlotNpc, ct)).Body[0]);
        await SetAsync(new(184, revision, "enable"));
        Assert.Equal(2, (await player.ReadUntilAsync(IsSlotNpc, ct)).Body[0]);
        Assert.Equal(1, (await player.ReadUntilAsync(IsSlotNpc, ct)).Body[0]);
        await SetAsync(new(184, revision, "disable"));
        Assert.Equal(2, (await player.ReadUntilAsync(IsSlotNpc, ct)).Body[0]);
        var seen = player.Frames.Count();
        await player.SendAsync(0x0024, outside, ct);
        await player.FenceAsync(ct);
        Assert.DoesNotContain(player.Frames.Skip(seen), IsSlotNpc);
    }

    private static bool IsSlotNpc(WireFrame frame) => frame.Is(0, 0x027F) && frame.Body.Length > 5
        && frame.Body[5..].IndexOf("[map]2 0[/map][npc]20188 "u8) == 0;

    [PvfFact]
    public async Task Native_window_opens_once_and_settles_each_fresh_execute()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var clock = new SlotClock();
        await using var server = await CharacterizationHost.StartAsync(new()
        {
            Clock = clock,
            Settings = new Dictionary<string, string?> { ["SlotMachine:MissWeight"] = "0" },
        }, ct);
        using var player = await server.EnterWorldAsync("slot-native", "native", "SlotNative", ct);
        await player.MoveToSharedAreaAsync(ct);
        await SetEnabledAsync(server, clock.Now, ct);

        Assert.Equal(new byte[] { 1 }, await NativeAsync(player, 0x02A9, ct));
        Assert.Empty(await RewardsAsync(server, ct));
        Assert.Empty(await server.QueryAsync("SELECT * FROM event_slot_machine_day;", ct));

        await Settle(2);
        var firstSequence = player.LastOutboundSequence;
        await player.SendAsync(0x02AA, [], ct, replaySequence: firstSequence);
        await player.FenceAsync(ct);
        Assert.Single(await RewardsAsync(server, ct));
        await Settle(1);
        await Settle(0);
        await player.FenceAsync(ct);
        Assert.Equal(new byte[] { 1 }, await NativeAsync(player, 0x02A9, ct));
        var exhausted = await player.ReadUntilAsync(frame => frame.Is(0, 0x03F6), ct);
        Assert.Equal(0, BinaryPrimitives.ReadUInt16LittleEndian(exhausted.Body));
        Assert.Equal(new byte[] { 0, 2 }, await NativeAsync(player, 0x02AA, ct));
        Assert.Equal(3, (await RewardsAsync(server, ct)).Count);

        async Task Settle(int remaining)
        {
            var reply = await NativeAsync(player, 0x02AA, ct);
            Assert.Equal(8, reply.Length);
            Assert.Equal(1, reply[0]);
            Assert.Equal(remaining, BinaryPrimitives.ReadUInt16LittleEndian(reply.AsSpan(1)));
            Assert.Equal(0, reply[3]);
            Assert.Equal(3, reply[4]);
        }
    }

    [PvfFact]
    public async Task Native_rounds_share_account_quota_settle_legacy_pending_reels_and_pay_only_once()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var clock = new SlotClock();
        await using var server = await CharacterizationHost.StartAsync(new()
        {
            Clock = clock,
            Settings = new Dictionary<string, string?> { ["SlotMachine:MissWeight"] = "0" },
        }, ct);
        using var player = await server.EnterWorldAsync("slot-player", "slot", "SlotPlayer", ct);
        await player.MoveToSharedAreaAsync(ct);

        Assert.Equal(new byte[] { 0, 2 }, await NativeAsync(player, 0x02A9, ct));
        await SetEnabledAsync(server, clock.Now, ct);
        Assert.Equal(new byte[] { 1 }, await NativeAsync(player, 0x02A9, ct));
        Assert.Empty(await RewardsAsync(server, ct));
        var first = await NativeAsync(player, 0x02AA, ct);
        Assert.Equal(1, first[0]);
        Assert.Equal(2, BinaryPrimitives.ReadUInt16LittleEndian(first.AsSpan(1)));
        Assert.Equal(1L, Assert.Single(await RewardsAsync(server, ct))[0]);

        var (mid, ticket) = await server.IssueTicketAsync("slot", ct);
        using var next = await server.ConnectAsync("slot-second", ct);
        await next.LoginAsync(mid, ticket, ct);
        await next.CreateCharacterAsync("SlotSecond", ct);
        await next.SelectCharacterAsync(ct, rosterIndex: 1);
        var state = Assert.Single(next.Frames, frame => frame.Is(0, 0x03F6));
        Assert.Equal(2, BinaryPrimitives.ReadUInt16LittleEndian(state.Body));
        await next.MoveToSharedAreaAsync(ct);
        // Rows written before the chat entry was retired may still hold reels; Execute settles them as they are.
        // Seed 0/0/0 so the mail write failure can be exercised deterministically.
        await server.ExecuteSqlAsync("UPDATE event_slot_machine_day SET pending_reels=0;", ct);
        await VerifyFailedMailKeepsPendingRoundAsync(server, next, ct);

        Assert.Equal(new byte[] { 1, 1, 0, 0, 3, 0, 0, 0 }, await NativeAsync(next, 0x02AA, ct));
        var rewards = await RewardsAsync(server, ct);
        Assert.Equal(2, rewards.Count);
        Assert.Equal(2L, rewards[1][0]);
        Assert.Equal(490002896L, rewards[1][1]);
        Assert.Equal(1L, rewards[1][2]);

        // Base-six 0/1/2 is a miss. It spends a chance and produces no item mail.
        await server.ExecuteSqlAsync("UPDATE event_slot_machine_day SET pending_reels=8;", ct);
        Assert.Equal(new byte[] { 1, 0, 0, 0, 3, 0, 1, 2 }, await NativeAsync(next, 0x02AA, ct));
        Assert.Equal(new byte[] { 0, 2 }, await NativeAsync(next, 0x02AA, ct));
        Assert.Equal(2, (await RewardsAsync(server, ct)).Count);

        var game = server.Services.GetRequiredService<ISlotMachineDomainService>();
        var session = Assert.IsType<Dfo.Server.Data.World.SelectedSessionIdentity>(
            server.Services.GetRequiredService<ISelectedSessionDomainService>().FindByWireUserId(next.WireUserId));
        Task<bool> RecordClear(Guid runId, int level) => TestGameplay.RunAsync(server.Services, () =>
            TestUseCase.RunAsync(server.Services, () => game.RecordClearAsync(session.AccountId, runId, 3, level, clock.Now, ct)));
        Task<SlotMachineView?> Read() => TestGameplay.RunAsync(server.Services, () =>
            TestUseCase.RunAsync(server.Services, () => game.ReadAsync(session.AccountId, clock.Now, ct)));
        void AssertView(SlotMachineView? view, int remaining, int daily, int clears)
        {
            Assert.NotNull(view);
            Assert.Equal((remaining, daily, clears), (view.Remaining, view.DailyRounds, view.RecommendedClears));
        }
        var firstRun = Guid.NewGuid();
        Assert.False(await RecordClear(Guid.NewGuid(), 86));
        Assert.True(await RecordClear(firstRun, 55));
        Assert.False(await RecordClear(firstRun, 55));
        AssertView(await Read(), 0, 3, 1);
        Assert.True(await RecordClear(Guid.NewGuid(), 55));
        AssertView(await Read(), 1, 4, 2);
        Assert.Equal(new byte[] { 1 }, await NativeAsync(next, 0x02A9, ct));
        var projected = await next.ReadUntilAsync(frame => frame.Is(0, 0x03F6)
            && frame.Body.Length == 6 && frame.Body[4] == 2, ct);
        Assert.Equal(1, BinaryPrimitives.ReadUInt16LittleEndian(projected.Body));
        for (var i = 2; i < 24; i++)
            Assert.True(await RecordClear(Guid.NewGuid(), 55));
        Assert.False(await RecordClear(Guid.NewGuid(), 55));
        AssertView(await Read(), 9, 12, 24);

        clock.Now = clock.Now.AddDays(2);
        AssertView(await Read(), 5, 5, 0);
        await SetEnabledAsync(server, clock.Now, ct, enabled: false);
        Assert.Null(await Read());
        Assert.Equal(new byte[] { 0, 2 }, await NativeAsync(next, 0x02A9, ct));
        Assert.Equal(2, (await RewardsAsync(server, ct)).Count);

        var attachment = Assert.Single(await server.QueryAsync("""
            SELECT a.attachment_id,a.item_template_id,a.item_count
            FROM mailbox_attachments a JOIN mailbox_messages m USING(message_id)
            WHERE m.receiver_character_id=2 AND a.item_template_id IS NOT NULL ORDER BY a.attachment_id LIMIT 1;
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
        var rewards = (await RewardsAsync(server, ct)).Count;
        await server.ExecuteSqlAsync("""
            CREATE TRIGGER test_slot_reject_mail BEFORE INSERT ON mailbox_messages
            BEGIN SELECT RAISE(ABORT, 'slot mail test failure'); END;
            """, ct);
        var sessions = server.Services.GetRequiredService<ISelectedSessionDomainService>();
        var session = Assert.IsType<Dfo.Server.Data.World.SelectedSessionIdentity>(sessions.FindByWireUserId(player.WireUserId));
        var game = server.Services.GetRequiredService<ISlotMachineDomainService>();
        var exception = await Assert.ThrowsAnyAsync<Exception>(() => TestGameplay.RunAsync(server.Services,
            () => TestUseCase.RunAsync(server.Services, () => game.PlayAsync(session, SlotMachineAction.Execute, ct))));
        Assert.Contains("slot mail test failure", exception.ToString());
        Assert.Equal(rewards, (await RewardsAsync(server, ct)).Count);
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

    private sealed class SlotClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = CharacterizationHost.Now;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
