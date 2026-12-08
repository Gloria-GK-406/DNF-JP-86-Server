using System.Buffers.Binary;
using System.Text;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Scheduling;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Events;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Networking.Tests.Characterization;

[Collection(CharacterizationCollection.Name)]
public sealed class PhantomAnvilWireTests
{
    [PvfFact]
    public async Task Area_chat_claims_real_assets_and_upgrades_the_mailed_instance_once()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await StartAsync("1", ct);

        long weaponUid;
        using (var client = await server.EnterWorldAsync("anvil", "anvil-wire", "Cupon", ct))
        {
            Assert.Contains("1=101030624", Notice(await ChatAsync(client, "!anvil", ct)));
            Assert.Contains("已寄出", Notice(await ChatAsync(client, "!anvil weapon 1", ct)));
            Assert.Contains("已领取", Notice(await ChatAsync(client, "!anvil weapon 2", ct)));
            Assert.Contains("已寄出", Notice(await ChatAsync(client, "!anvil daily", ct)));
            Assert.Contains("已领取", Notice(await ChatAsync(client, "!anvil daily", ct)));
            Assert.Contains("当前角色背包", Notice(await ChatAsync(client, "!anvil up 0", ct)));

            var weapon = await AttachmentAsync(server, 101030624, ct);
            weaponUid = weapon.Uid;
            await ClaimAsync(client, weapon.Id, ct);
            Assert.Contains("当前可用 0", Notice(await ChatAsync(client, "!anvil up 0", ct)));
            await ClaimAsync(client, (await AttachmentAsync(server, 490000660, ct)).Id, ct);
            var slot = Assert.Single(await server.QueryAsync($"SELECT slot_index FROM item_slots WHERE kind='world' AND id={weaponUid};", ct));
            var ordinary = new byte[16];
            BinaryPrimitives.WriteInt16LittleEndian(ordinary.AsSpan(2), checked((short)(long)slot[0]!));
            BinaryPrimitives.WriteInt32LittleEndian(ordinary.AsSpan(4), 101030624);
            BinaryPrimitives.WriteInt16LittleEndian(ordinary.AsSpan(8), -1);
            BinaryPrimitives.WriteInt16LittleEndian(ordinary.AsSpan(10), -1);
            var refusal = await RequestAsync(client, 0x0050, ordinary, ct);
            Assert.Equal(new byte[] { 0, 0x13 }, Assert.Single(refusal, frame => frame.Is(1, 0x0050)).Body.ToArray());

            Assert.Contains("需锤 1，持有 1", Notice(await ChatAsync(client, "!anvil", ct)));
            var sequence = checked((ushort)(client.LastOutboundSequence + 1));
            var attempt = await ChatAsync(client, "!anvil up 0", ct);
            Assert.Contains("当前 +1", Notice(attempt));
            Assert.Contains(attempt, frame => frame.Is(0, 0x000E));
            Assert.Equal(1, await LevelAsync(server, weaponUid, ct));
            Assert.Equal(1L, (await AttachmentAsync(server, 490000662, ct)).Count);
            await ChatAsync(client, "!anvil up 0", ct, sequence);
            Assert.Equal(1L, (await AttachmentAsync(server, 490000662, ct)).Count);

            Assert.Contains("重新查看报价", Notice(await ChatAsync(client, "!anvil up 0", ct)));
            Assert.Contains("当前可用 0", Notice(await ChatAsync(client, "!anvil up 1", ct)));
            Assert.Equal(1, await LevelAsync(server, weaponUid, ct));
            await RequestAsync(client, 0x0007, [], ct);
        }

        var (account, ticket) = await server.IssueTicketAsync("anvil-wire", ct);
        using var reconnect = await server.ConnectAsync("anvil-reconnect", ct);
        await reconnect.LoginAsync(account, ticket, ct);
        await reconnect.SelectCharacterAsync(ct);
        Assert.Contains(reconnect.Frames, frame => IsClaimState(frame, 1, 1));
        Assert.Contains("+1 → +2", Notice(await ChatAsync(reconnect, "!anvil", ct)));
        Assert.Contains("已领取", Notice(await ChatAsync(reconnect, "!anvil daily", ct)));
        Assert.Equal(1, await LevelAsync(server, weaponUid, ct));
        await RequestAsync(reconnect, 0x0007, [], ct);

        var (sameAccount, newTicket) = await server.IssueTicketAsync("anvil-wire", ct);
        using var otherCharacter = await server.ConnectAsync("anvil-alt", ct);
        await otherCharacter.LoginAsync(sameAccount, newTicket, ct);
        await otherCharacter.CreateCharacterAsync("Otra", ct);
        await otherCharacter.SelectCharacterAsync(ct, rosterIndex: 1);
        Assert.Contains("已领取", Notice(await ChatAsync(otherCharacter, "!anvil weapon 1", ct)));
        Assert.Contains("已领取", Notice(await ChatAsync(otherCharacter, "!anvil daily", ct)));
    }

    [PvfFact]
    public async Task Arena_entry_and_live_refresh_follow_the_activity_and_native_request_writes_items()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await StartAsync("12", ct, enable: false);
        var content = server.Services.GetRequiredService<IPhantomAnvilContentSource>().Load();
        var experience = server.Services.GetRequiredService<IExperienceRuleService>().CharacterScale().ExperienceForLevel(86);
        using var client = await server.EnterWorldAsync("anvil-scene", "anvil-scene-wire", "Cupon", ct,
            () => server.ExecuteSqlAsync($"UPDATE characters SET level=86,exp={experience},tutorial_completed=1,last_inn_town_id=2;", ct));
        var move = new byte[15];
        move[0] = 2;
        move[1] = 2;
        BinaryPrimitives.WriteInt16LittleEndian(move.AsSpan(2), 2440);
        BinaryPrimitives.WriteInt16LittleEndian(move.AsSpan(4), 260);
        Assert.Equal(content.HasNpc ? [2] : Array.Empty<int>(), Modes(await RequestAsync(client, 0x0024, move, ct)));
        var dailyRequest = new byte[8];
        BinaryPrimitives.WriteInt32LittleEndian(dailyRequest, 234);
        BinaryPrimitives.WriteInt32LittleEndian(dailyRequest.AsSpan(4), 2);
        Assert.DoesNotContain(await RequestAsync(client, 0x02B1, dailyRequest, ct), frame => frame.Is(0, 0x0271));
        Assert.Empty(await server.QueryAsync("SELECT * FROM mailbox_attachments WHERE item_template_id=490000659;", ct));
        Assert.Equal(content.HasNpc ? [2, 1] : Array.Empty<int>(), await RefreshAsync("enable", 1, open: true));
        Assert.Equal(content.HasNpc ? [2] : Array.Empty<int>(), await RefreshAsync("disable", 2, open: false));
        Assert.Equal(content.HasNpc ? [2, 1] : Array.Empty<int>(), await RefreshAsync("enable", 3, open: true));

        const int phantomLightSword = 101040424;
        var weaponRequest = new byte[12];
        BinaryPrimitives.WriteInt32LittleEndian(weaponRequest, 234);
        BinaryPrimitives.WriteInt32LittleEndian(weaponRequest.AsSpan(4), 1);
        BinaryPrimitives.WriteInt32LittleEndian(weaponRequest.AsSpan(8), phantomLightSword);
        await ClaimStateAsync(weaponRequest, 0, 0);
        BinaryPrimitives.WriteInt32LittleEndian(weaponRequest.AsSpan(8), 2);
        await ClaimStateAsync(weaponRequest, 1, 0);
        BinaryPrimitives.WriteInt32LittleEndian(weaponRequest.AsSpan(8), 1);
        await ClaimStateAsync(weaponRequest, 1, 0);
        await ClaimStateAsync(dailyRequest, 1, 1);
        await ClaimStateAsync(dailyRequest, 1, 1);
        var weapon = await AttachmentAsync(server, phantomLightSword, ct);
        await ClaimAsync(client, weapon.Id, ct);
        await ClaimAsync(client, (await AttachmentAsync(server, 490000659, ct)).Id, ct);
        var boxSlot = Assert.Single(await server.QueryAsync("SELECT slot_index FROM item_slots WHERE id=490000659 AND owner_scope='character';", ct));
        var box = new byte[2];
        BinaryPrimitives.WriteInt16LittleEndian(box, checked((short)(long)boxSlot[0]!));
        await RequestAsync(client, 0x00A0, box, ct);
        var hammerStack = Assert.Single(await server.QueryAsync("SELECT slot_index, count FROM item_slots WHERE id=490000660 AND owner_scope='character';", ct));
        Assert.Equal(5L, hammerStack[1]);
        const string potionQuery = "SELECT slot_index, count FROM item_slots WHERE id=490000661 AND owner_scope='character';";
        var potion = Assert.Single(await server.QueryAsync(potionQuery, ct));
        Assert.Equal(3L, potion[1]);
        var weaponSlot = Assert.Single(await server.QueryAsync($"SELECT slot_index FROM item_slots WHERE kind='world' AND id={weapon.Uid};", ct));
        var body = new byte[16];
        BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(2), checked((short)(long)weaponSlot[0]!));
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(4), phantomLightSword);
        BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(8), checked((short)(long)hammerStack[0]!));
        BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(10), -1);
        await RequestAsync(client, 0x02B0, [1, 0], ct);
        await RequestAsync(client, 0x02B0, [2, 3], ct);
        var frames = await RequestAsync(client, 0x0050, body, ct);
        Assert.Equal(content.HasNpc ? 1 : 0, Assert.Single(frames, frame => frame.Is(1, 0x0050)).Body[0]);
        Assert.Equal(content.HasNpc ? 1 : 0, await LevelAsync(server, weapon.Uid, ct));
        if (content.HasNpc)
        {
            Assert.Equal(1L, (await AttachmentAsync(server, 490000662, ct)).Count);
            Assert.Equal(4L, Assert.Single(await server.QueryAsync("SELECT count FROM item_slots WHERE id=490000660 AND owner_scope='character';", ct))[0]);
            AssertNativeResult(frames, oldLevel: 0, newLevel: 1, hammers: 4);
            await RequestAsync(client, 0x02B0, [2, 2], ct);
            AssertNativeResult(await RequestAsync(client, 0x0050, body, ct), oldLevel: 1, newLevel: 2, hammers: 3);
            Assert.Equal(2, await LevelAsync(server, weapon.Uid, ct));
            Assert.Equal(1L, (await AttachmentAsync(server, 490000663, ct)).Count);
        }

        void AssertNativeResult(WireFrame[] result, byte oldLevel, byte newLevel, int hammers)
        {
            var ack = Assert.Single(result, frame => frame.Is(1, 0x0050));
            Assert.Equal(1, ack.Body[0]);
            Assert.Equal(hammers, BinaryPrimitives.ReadInt32LittleEndian(ack.Body[4..]));
            Assert.Equal(oldLevel, ack.Body[11]);
            Assert.Equal(newLevel, ack.Body[13]);
            var deltas = result.Where(frame => frame.Is(0, 0x000E) && frame.Body[0] == 0).ToArray();
            Assert.NotEmpty(deltas);
            Assert.All(deltas, frame =>
            {
                var count = BinaryPrimitives.ReadUInt16LittleEndian(frame.Body[1..]);
                for (var index = 0; index < count; index++)
                    Assert.NotEqual((short)(long)weaponSlot[0]!, BinaryPrimitives.ReadInt16LittleEndian(frame.Body[(3 + index * 101)..]));
            });
        }

        move[1] = 4;
        BinaryPrimitives.WriteInt16LittleEndian(move.AsSpan(2), 1245);
        BinaryPrimitives.WriteInt16LittleEndian(move.AsSpan(4), 145);
        await RequestAsync(client, 0x0024, move, ct);
        var teleport = new byte[13];
        BinaryPrimitives.WriteInt16LittleEndian(teleport, checked((short)(long)potion[0]!));
        BinaryPrimitives.WriteInt32LittleEndian(teleport.AsSpan(2), 490000661);
        teleport[7] = 2;
        teleport[8] = 2;
        BinaryPrimitives.WriteInt16LittleEndian(teleport.AsSpan(9), 2440);
        BinaryPrimitives.WriteInt16LittleEndian(teleport.AsSpan(11), 290);
        await ChangeAsync(server, new(2453, 4, "disable"), ct);
        await client.ReadUntilAsync(frame => frame.Is(0, 0x006C), ct);
        await client.FenceAsync(ct);
        Assert.Contains(await RequestAsync(client, 0x00ED, teleport, ct), frame => frame.Is(1, 0x00ED) && frame.Body[0] == 0);
        Assert.Equal(3L, Assert.Single(await server.QueryAsync(potionQuery, ct))[1]);
        await ChangeAsync(server, new(2453, 5, "enable"), ct);
        await client.ReadUntilAsync(frame => frame.Is(0, 0x006C), ct);
        await client.FenceAsync(ct);
        var sequence = checked((ushort)(client.LastOutboundSequence + 1));
        var transfer = await RequestAsync(client, 0x00ED, teleport, ct, sequence);
        if (content.HasNpc)
        {
            Assert.DoesNotContain(transfer, frame => frame.Is(1, 0x00ED));
            AssertAnvilArrival(transfer);
            Assert.Contains(transfer, frame => frame.Is(0, 0x00AC));
            Assert.Equal(2L, Assert.Single(await server.QueryAsync(potionQuery, ct))[1]);
            Assert.Equal(new CharacterPositionState(2, 2, 2440, 290, 0),
                server.Services.GetRequiredService<ITownAreaDomainService>().Find(new CharacterId(1))!.Position);
            AssertAnvilArrival(await RequestAsync(client, 0x00ED, teleport, ct, sequence));
            Assert.Equal(2L, Assert.Single(await server.QueryAsync(potionQuery, ct))[1]);
        }
        else
        {
            Assert.Contains(transfer, frame => frame.Is(1, 0x00ED) && frame.Body[0] == 0);
            Assert.Equal(3L, Assert.Single(await server.QueryAsync(potionQuery, ct))[1]);
        }

        static void AssertAnvilArrival(WireFrame[] frames)
        {
            var area = Array.FindIndex(frames, frame => frame.Is(0, 0x0017));
            Assert.True(area >= 0);
            Assert.Empty(Modes(frames.Take(area + 1)));
            Assert.Equal([2, 1], Modes(frames.Skip(area + 1)));
        }

        async Task ClaimStateAsync(byte[] request, byte weaponClaimed, byte dailyClaimed)
        {
            var frames = await RequestAsync(client, 0x02B1, request, ct);
            Assert.DoesNotContain(frames, frame => frame.Is(1, 0x02B1));
            Assert.Equal(new byte[] { weaponClaimed, dailyClaimed, 20 },
                Assert.Single(frames, frame => frame.Is(0, 0x0271)).Body.ToArray());
        }

        async Task<int[]> RefreshAsync(string action, int revision, bool open)
        {
            var before = client.Frames.Count();
            await ChangeAsync(server, new EventChange(2453, revision, action), ct);
            await client.ReadUntilAsync(frame => frame.Is(0, 0x006C), ct);
            await client.FenceAsync(ct);
            var refresh = client.Frames.Skip(before).ToArray();
            var calendar = Assert.Single(refresh, frame => frame.Is(0, 0x006C));
            byte[] calendarEntry = [234, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 5];
            Assert.Equal(open, calendar.Body.IndexOf(calendarEntry) >= 0);
            Assert.Equal(open, refresh.Any(frame => frame.Is(0, 0x0271)));
            return Modes(refresh);
        }

        static int[] Modes(IEnumerable<WireFrame> frames) => frames
            .Where(frame => frame.Is(0, 0x027F) && Encoding.ASCII.GetString(frame.Body[5..]) ==
                "[map]2 2[/map][npc]367 `left` 2440 260 0[/npc]")
            .Select(frame => (int)frame.Body[0]).ToArray();
    }

    [PvfFact]
    public async Task Daily_reset_refreshes_the_live_native_panel_without_reopening_the_weapon_claim()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var clock = new AnvilClock();
        await using var server = await StartAsync("5", ct, clock: clock);
        using var client = await server.EnterWorldAsync("anvil-reset", "anvil-reset-wire", "Cupon", ct);
        byte[] daily = [234, 0, 0, 0, 2, 0, 0, 0];
        byte[] weapon = [234, 0, 0, 0, 1, 0, 0, 0, 2, 0, 0, 0];
        Assert.Contains(client.Frames, frame => IsClaimState(frame, 0, 0));
        Assert.Contains(await RequestAsync(client, 0x02B1, weapon, ct), frame => IsClaimState(frame, 1, 0));
        var yesterdayDailySequence = checked((ushort)(client.LastOutboundSequence + 1));
        Assert.Contains(await RequestAsync(client, 0x02B1, daily, ct), frame => IsClaimState(frame, 1, 1));

        var reset = server.Services.GetRequiredService<IDailyResetRuleService>();
        var nextDay = reset.PeriodStart(clock.GetUtcNow()).AddDays(1);
        var registration = Assert.Single(server.Services.GetServices<ScheduledTaskRegistration>(),
            task => task.Id == PhantomAnvilDailyRefresh.TaskId);
        Assert.Equal(nextDay, registration.Schedule.NextOccurrence(clock.GetUtcNow()));
        clock.Now = nextDay;

        var state = new ScheduledTaskRunState { Requested = nextDay };
        await server.Services.GetRequiredService<ICommandBus>().SendInternalAsync(
            new ScheduledGameplayTaskCommand(registration.Id, state, 1),
            new(GameplayCallSource.Timer, GameplayCallChain.NewRoot(GameplayCallSource.Timer),
                $"timer:ScheduledTaskHostedService/{registration.Id}", InternalCommandCancellation.BodyOnly), ct);
        await client.ReadUntilAsync(frame => IsClaimState(frame, 1, 0), ct);

        Assert.DoesNotContain(await RequestAsync(client, 0x02B1, daily, ct, yesterdayDailySequence),
            frame => IsClaimState(frame, 1, 1));
        Assert.Equal(1L, Assert.Single(await server.QueryAsync(
            "SELECT COUNT(*) FROM mailbox_attachments WHERE item_template_id=490000659;", ct))[0]);
        Assert.Contains(await RequestAsync(client, 0x02B1, weapon, ct), frame => IsClaimState(frame, 1, 0));
        Assert.Contains(await RequestAsync(client, 0x02B1, daily, ct), frame => IsClaimState(frame, 1, 1));
        Assert.Equal(1L, Assert.Single(await server.QueryAsync(
            "SELECT COUNT(*) FROM mailbox_attachments WHERE item_template_id=101040424;", ct))[0]);
        Assert.Equal(2L, Assert.Single(await server.QueryAsync(
            "SELECT COUNT(*) FROM mailbox_attachments WHERE item_template_id=490000659;", ct))[0]);
    }

    [PvfFact]
    public async Task Success_rewards_high_tier_once_and_failed_attempt_resets_the_same_weapon()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await StartAsync("229", ct);
        using var client = await server.EnterWorldAsync("anvil-tiers", "anvil-tiers-wire", "Cupon", ct);
        await ChatAsync(client, "!anvil weapon 1", ct);
        await ChatAsync(client, "!anvil daily", ct);
        var weapon = await AttachmentAsync(server, 101030624, ct);
        await ClaimAsync(client, weapon.Id, ct);
        await ClaimAsync(client, (await AttachmentAsync(server, 490000660, ct)).Id, ct);

        var ninth = await AtLevelAsync(8, 99_999);
        Assert.Equal(PhantomAnvilOutcome.Succeeded, ninth.Outcome);
        Assert.Equal(42, ninth.Mailed!.ItemId);
        Assert.Equal(1L, (await AttachmentAsync(server, 42, ct)).Count);

        var first = await AtLevelAsync(9, 99_999);
        Assert.Equal(PhantomAnvilOutcome.Succeeded, first.Outcome);
        Assert.Equal(145, first.Hammers);
        Assert.Equal(490000673, first.Mailed!.ItemId);
        var duplicate = await AtLevelAsync(9, 99_999);
        Assert.Equal(PhantomAnvilOutcome.Succeeded, duplicate.Outcome);
        Assert.Equal(90, duplicate.Hammers);
        Assert.Null(duplicate.Mailed);
        Assert.Equal(1L, (await AttachmentAsync(server, 490000673, ct)).Count);

        var failed = await AtLevelAsync(9, 0);
        Assert.Equal(PhantomAnvilOutcome.Failed, failed.Outcome);
        Assert.Equal(35, failed.Hammers);
        Assert.Equal(11, failed.Mailed!.Count);
        Assert.Equal(490000660, failed.Mailed.ItemId);
        Assert.Equal(0, await LevelAsync(server, weapon.Uid, ct));

        Task<PhantomAnvilResult> AtLevelAsync(byte level, int draw) => TestGameplay.RunAsync(server.Services, () =>
            TestUseCase.RunAsync(server.Services, async () =>
            {
                var session = server.Services.GetRequiredService<ISelectedSessionDomainService>().FindByCharacter(new CharacterId(1))!;
                var gear = await server.Services.GetRequiredService<IEquipmentDomainService>().Of(session.CharacterId)
                    .FindAsync(checked((int)weapon.Uid), ct);
                await gear!.SetReinforcementLevelAsync(level, ct);
                var anvil = ActivatorUtilities.CreateInstance<PhantomAnvilDomainService>(server.Services, new FixedRoll(draw));
                return await anvil.UseAsync(session, PhantomAnvilAction.Upgrade, level, ct);
            }));
    }

    private static async Task<CharacterizationHost> StartAsync(string dailyHammers, CancellationToken ct, bool enable = true,
        TimeProvider? clock = null)
    {
        var server = await CharacterizationHost.StartAsync(new CharacterizationOptions
        {
            Clock = clock,
            Settings = new Dictionary<string, string?>
            {
                ["PhantomAnvil:Enabled"] = "true",
                ["PhantomAnvil:EnableTownNpc"] = "true",
                ["PhantomAnvil:DailyHammers"] = dailyHammers,
            },
        }, ct);
        try
        {
            var now = server.Services.GetRequiredService<TimeProvider>().GetUtcNow();
            var id = PhantomAnvilEvent.Definition.EventId;
            await ChangeAsync(server, new(id, 0, "configure", "幻影强化铁砧", "幻影铁砧",
                "", "", "", now.AddDays(-1), now.AddDays(1)), ct);
            if (enable) await ChangeAsync(server, new(id, 1, "enable"), ct);
            return server;
        }
        catch
        {
            await server.DisposeAsync();
            throw;
        }
    }

    private static Task ChangeAsync(CharacterizationHost server, EventChange change, CancellationToken ct) =>
        TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, async () =>
        {
            var now = server.Services.GetRequiredService<TimeProvider>().GetUtcNow();
            var list = await server.Services.GetRequiredService<IEventManagementDomainService>()
                .ChangeAsync(change, "test", now, ct);
            var revision = list.Entries.Single(entry => entry.EventId == change.EventId).Revision;
            await server.Services.GetRequiredService<IEventService>()
                .EnqueueAsync(new ManagedEventConfigurationChanged(change.EventId, revision), ct);
            return list;
        }));

    private static bool IsClaimState(WireFrame frame, byte weaponClaimed, byte dailyClaimed) =>
        frame.Is(0, 0x0271) && frame.Body.Length == 3
        && frame.Body[0] == weaponClaimed && frame.Body[1] == dailyClaimed && frame.Body[2] == 20;

    private sealed class AnvilClock : TimeProvider
    {
        private long ticks = CharacterizationHost.Now.UtcTicks;
        public DateTimeOffset Now { set => Interlocked.Exchange(ref ticks, value.UtcTicks); }
        public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref ticks), TimeSpan.Zero);
    }

    private sealed class FixedRoll(int value) : IEquipmentReinforcementRollSource
    {
        public int Next(int exclusiveUpperBound)
        {
            Assert.Equal(100_000, exclusiveUpperBound);
            return value;
        }
    }

    private static Task<WireFrame[]> ChatAsync(WireClient client, string command, CancellationToken ct, ushort? sequence = null)
    {
        var text = Encoding.ASCII.GetBytes(command);
        var body = new byte[11 + text.Length];
        body[0] = 3;
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(7), text.Length);
        text.CopyTo(body.AsSpan(11));
        return RequestAsync(client, 0x0011, body, ct, sequence);
    }

    private static string Notice(WireFrame[] frames)
    {
        var body = Assert.Single(frames, frame => frame.Is(0, 0x01F7)).Body;
        Assert.Equal((byte)2, body[0]);
        return Encoding.UTF8.GetString(body[5..]);
    }

    private static async Task ClaimAsync(WireClient client, long attachment, CancellationToken ct)
    {
        var body = new byte[sizeof(uint)];
        BinaryPrimitives.WriteUInt32LittleEndian(body, checked(0x40000000u + (uint)attachment));
        var frames = await RequestAsync(client, 0x005F, body, ct);
        Assert.Equal((byte)1, Assert.Single(frames, frame => frame.Is(1, 0x005F)).Body[0]);
    }

    private static async Task<(long Id, long Uid, long Count)> AttachmentAsync(CharacterizationHost server,
        int itemId, CancellationToken ct)
    {
        var row = Assert.Single(await server.QueryAsync($"""
            SELECT attachment_id, source_item_uid, item_count FROM mailbox_attachments WHERE item_template_id={itemId};
            """, ct));
        return ((long)row[0]!, (long)row[1]!, (long)row[2]!);
    }

    private static async Task<int> LevelAsync(CharacterizationHost server, long uid, CancellationToken ct)
    {
        var row = Assert.Single(await server.QueryAsync($"SELECT item_core FROM items WHERE item_uid={uid};", ct));
        return ((byte[])row[0]!)[9] & 0x1F;
    }

    private static async Task<WireFrame[]> RequestAsync(WireClient client, ushort type, byte[] body, CancellationToken ct,
        ushort? sequence = null)
    {
        var skip = client.Frames.Count();
        await client.SendAsync(type, body, ct, sequence);
        await client.FenceAsync(ct);
        return client.Frames.Skip(skip).ToArray();
    }
}
