using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;
using Dfo.Server.Networking.Tests.Characterization;
using Dfo.Server.Protocol.Game.Dungeons;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;
using static Dfo.Server.Networking.Tests.Characterization.CharacterizationSteps;

namespace Dfo.Server.Networking.Tests.Integration;

[Collection(CharacterizationCollection.Name)]
public sealed class GuessNumberWireTests
{
    private const int Dungeon = 33;
    private const int EventId = 2359;
    private const ushort Guess = 0x04D5;
    private const ushort State = 0x049D;
    private const ushort ItemUse = 0x0204;
    private const string Login = "guess-number-player";

    [PvfFact]
    public async Task Robot_placement_and_exchange_follow_live_activation_and_area_changes()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var now = CharacterizationHost.Now;
        await using var host = await CharacterizationHost.StartAsync(new()
        {
            Settings = new Dictionary<string, string?> { ["GuessNumber:EnableTownNpc"] = "true" },
        }, ct);
        var events = host.Services.GetRequiredService<IEventManagementDomainService>();
        var notifications = host.Services.GetRequiredService<IEventService>();
        const byte level = 17;
        var exp = host.Services.GetRequiredService<IExperienceRuleService>().CharacterScale().ExperienceForLevel(level);
        var revision = 0L;
        await ApplyAsync(new(EventId, revision, "configure", "Guess Number", "Guess", "", "", "",
            now.AddDays(-1), now.AddDays(1)));
        using var player = await host.EnterWorldAsync("guess NPC", "guess-npc", "GuessNpc", ct,
            () => host.ExecuteSqlAsync($"UPDATE characters SET tutorial_completed=1,last_inn_town_id=2,level={level},exp={exp} WHERE character_id=1;", ct));
        await TestGameplay.RunAsync(host.Services, () => TestUseCase.RunAsync(host.Services,
            () => host.Services.GetRequiredService<IItemGrantDomainService>().GrantAllPersistentAsync(new(1), 490001872, 2, ct)));
        Assert.Empty(Modes(player.Frames));
        Assert.Equal<int>(new[] { 2 }, await MoveAsync(2));
        Assert.Equal(new byte[] { 0, 0 }, (await ExchangeAsync()).Body.ToArray());
        Assert.Equal<int>(new[] { 2, 1 }, await ChangeAsync("enable"));
        Assert.Equal(2L, await ItemCountAsync(490001872));
        var exchange = await ExchangeAsync();
        Assert.True(exchange.Body[0] == 1, Convert.ToHexString(exchange.Body));
        Assert.Equal(1L, await ItemCountAsync(490001873));
        Assert.Equal(1L, await ItemCountAsync(490001872));
        Assert.Equal<int>(new[] { 2 }, await ChangeAsync("disable"));
        Assert.Equal(new byte[] { 0, 0 }, (await ExchangeAsync()).Body.ToArray());
        Assert.Empty(await MoveAsync(0));
        Assert.Empty(await ChangeAsync("enable"));
        Assert.Equal(new byte[] { 0, 0 }, (await ExchangeAsync()).Body.ToArray());
        Assert.Equal<int>(new[] { 2, 1 }, await MoveAsync(2));

        async Task<WireFrame> ExchangeAsync()
        {
            byte[] purchase = [.. U32(490001873), .. U32(1), .. U32(1281), .. U32(20157)];
            await player.SendAsync(0x0015, purchase, ct);
            var reply = await player.ReadUntilAsync(frame => frame.Is(1, 0x0015), ct);
            await player.FenceAsync(ct);
            return reply;
        }

        async Task<long> ItemCountAsync(int id) => Convert.ToInt64(Assert.Single(await host.QueryAsync(
            $"SELECT COALESCE(SUM(count),0) FROM item_slots WHERE owner_id=1 AND id={id};", ct))[0]);

        async Task ApplyAsync(EventChange change)
        {
            await TestGameplay.RunAsync(host.Services, () => TestUseCase.RunAsync(host.Services, async () =>
            {
                var list = await events.ChangeAsync(change, "guess-npc-wire-test", now, ct);
                revision = list.Entries.Single(row => row.EventId == EventId).Revision;
                await notifications.EnqueueAsync(new ManagedEventConfigurationChanged(EventId, revision), ct);
                return list;
            }));
        }

        async Task<int[]> ChangeAsync(string action)
        {
            var start = player.Frames.Count();
            await ApplyAsync(new(EventId, revision, action));
            var calendar = await player.ReadUntilAsync(f => f.Is(0, 0x006C), ct);
            Assert.Equal(action == "enable", calendar.Body.IndexOf("Guess Number"u8) >= 0);
            await player.FenceAsync(ct);
            return Modes(player.Frames.Skip(start));
        }

        async Task<int[]> MoveAsync(byte area)
        {
            var start = player.Frames.Count();
            var body = new byte[15];
            body[0] = 2;
            body[1] = area;
            BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(2), 650);
            BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(4), 208);
            await player.SendAsync(0x0024, body, ct);
            await player.FenceAsync(ct);
            return Modes(player.Frames.Skip(start));
        }

        static int[] Modes(IEnumerable<WireFrame> frames) => frames
            .Where(frame => frame.Is(0, 0x027F) && frame.Body[5..].SequenceEqual(
                "[map]2 2[/map][npc]20157 `left` 650 208 0[/npc]"u8))
            .Select(frame => (int)frame.Body[0]).ToArray();
    }

    [PvfFact]
    public async Task Recommended_monster_drops_feed_guesses_and_claims_through_the_real_wire()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var clock = new GuessClock();
        await using var host = await CharacterizationHost.StartAsync(new() { Clock = clock }, ct);
        T Get<T>() where T : notnull => host.Services.GetRequiredService<T>();
        Task<T> Write<T>(Func<ValueTask<T>> call) => TestGameplay.RunAsync(host.Services,
            () => TestUseCase.RunAsync(host.Services, call));

        var evt = Get<IEventManagementDomainService>();
        Assert.False(await evt.IsOpenAsync<GuessNumberEvent>(clock.GetUtcNow(), ct));
        var dungeon = Assert.IsType<DungeonDefinition>(await Get<IDungeonDefinitionSource>().GetAsync(Dungeon, ct));
        var level = Math.Max(17, dungeon.RecommendedLevels.Count == 2 ? dungeon.RecommendedLevels[0] : dungeon.MinimumRequiredLevel);
        var exp = Get<IExperienceRuleService>().CharacterScale().ExperienceForLevel(checked((byte)level));
        var now = clock.GetUtcNow();
        await Write(() => evt.ChangeAsync(new(EventId, 0, "configure", "猜数活动", "猜数", "", "", "",
            now.AddHours(-1), now.AddDays(3), JsonSerializer.SerializeToElement(new { dailyRounds = 1, boxDropPercent = 100 })),
            "test", now, ct));
        await Write(() => evt.ChangeAsync(new(EventId, 1, "enable"), "test", now, ct));
        Assert.True(await evt.IsOpenAsync<GuessNumberEvent>(now, ct));
        using var player = await host.EnterWorldAsync("guess number", Login, "GuessFirst", ct, async () =>
            await host.ExecuteSqlAsync($"UPDATE characters SET level={level}, exp={exp} WHERE character_id=1;", ct));
        await ReportTownAsync(player, ct);
        Assert.Contains(player.Frames, f => f.Is(0, 0x006C) && f.Body.IndexOf(U16(EventId)) >= 0);
        Assert.Equal(new byte[10], LatestState(player)[37..47]);
        Assert.Equal(new byte[] { 0, 2 }, await SubmitAsync(player, 0, 55, ct));

        var runs = Get<IDungeonRunEntryDomainService>();
        var cell = new MazeCell(0, 0);
        var layout = new DungeonLayout(Dungeon, 0, 1, 1, cell, cell, 4801, 9,
            new Dictionary<MazeCell, DungeonCellDefinition> { [cell] = DungeonCellDefinition.Fixed(4801) });
        var runId = DungeonRunId.New();
        var dropContext = new MonsterDropContext(runId, Dungeon, layout.Seed, cell, 4801, DungeonDifficulty.Normal, 1,
            level, 3, new(1), [new(new(1), new(1))], new(new Dictionary<DropDrawEntry, int> { [DropDrawEntry.World] = 2 }))
        { AllowsActivityMonsterDrops = true };
        var loot = Get<IMonsterDropDomainService>();
        async Task<IReadOnlyList<RolledDrop>> DrawAsync(MonsterDropContext context) =>
            await loot.GenerateGroundAsync(1, context, ct);
        Assert.DoesNotContain(await DrawAsync(dropContext with { AllowsActivityMonsterDrops = false }),
            drop => drop.ItemId == GuessNumberEvent.DigitalBox);
        var boxes = (await DrawAsync(dropContext)).Where(drop => drop.ItemId == GuessNumberEvent.DigitalBox).ToArray();
        Assert.Equal(2, boxes.Length);
        Assert.All(boxes, drop => Assert.Equal(RolledDropDelivery.Ground, drop.Delivery));
        var actor = new DungeonCellActorState(1, new(1, checked((byte)level), 3), false, false, boxes);
        await Write(() => ValueTask.FromResult(runs.PreparePartyEntry([new(new(1), new(1), 0, true)], layout,
            0, new(cell, 4801, 1, [actor], []), runId, now)));
        var selected = Get<ISelectedSessionDomainService>().FindByCharacter(new(1))
            ?? throw new InvalidOperationException("Test character has no selected-session generation.");
        await TestGameplay.RunAsync(host.Services, () =>
        {
            Get<DungeonRunDeliveryRegistry>().Register(runId, [selected]);
            return Task.CompletedTask;
        });
        await player.SendAsync(0x0025, new byte[8], ct);
        await player.FenceAsync(ct);
        var death = new byte[62];
        BinaryPrimitives.WriteUInt32LittleEndian(death, actor.Sequence);
        BinaryPrimitives.WriteUInt16LittleEndian(death.AsSpan(4), player.WireUserId);
        await player.SendAsync(0x0027, death, ct);
        await player.FenceAsync(ct);
        var floor = Get<IDungeonRunQueryDomainService>().Find(new CharacterId(1))!.CurrentCellState.GroundItems
            .Where(item => item.ItemId == GuessNumberEvent.DigitalBox).ToArray();
        Assert.Equal(2, floor.Length);
        foreach (var item in floor)
        {
            await player.SendAsync(0x002B, U16(item.Number), ct);
            Assert.Equal(1, (await player.ReadUntilAsync(frame => frame.Is(1, 0x002B), ct)).Body[0]);
        }
        var result = Convert.FromHexString("0000000101000000000032320200000001000000000000002E6E0000302000002E6E0000483D0000090000000000000000EA8508F3");
        await player.SendAsync(0x002E, result, ct);
        await player.FenceAsync(ct);
        await player.SendAsync(0x002E, result, ct);
        await player.FenceAsync(ct);
        Assert.True(Get<IDungeonRunQueryDomainService>().Find(new CharacterId(1))?.IsSettled);
        Assert.Equal(0, await MailedAsync(GuessNumberEvent.DigitalBox));

        await player.SendAsync(0x0007, [], ct);
        await player.FenceAsync(ct);
        await player.SelectCharacterAsync(ct);
        await ReportTownAsync(player, ct);
        var boxSlot = (ushort)await ScalarAsync($"SELECT slot_index FROM item_slots WHERE owner_id=1 AND id={GuessNumberEvent.DigitalBox};");
        var beforeBox = player.Frames.Count();
        Assert.Equal(0, await UseAsync(player, boxSlot, ct, tail1: 5));
        Assert.Equal(0, await UseAsync(player, boxSlot, ct, tail2: 2));
        Assert.DoesNotContain(player.Frames.Skip(beforeBox), frame => frame.Is(0, 0x01F7));
        Assert.Equal(1, await UseAsync(player, boxSlot, ct));
        var boxDigits = LatestState(player)[37..47].ToArray();
        Assert.Equal(1, boxDigits.Sum(x => (int)x));
        var boxDigit = Array.IndexOf(boxDigits, (byte)1);
        Assert.Equal($"开出数字 {boxDigit}",
            DigitNotice(Assert.Single(player.Frames.Skip(beforeBox), frame => frame.Is(0, 0x01F7))));
        Assert.Equal(1, await ScalarAsync($"SELECT count FROM item_slots WHERE owner_id=1 AND id={GuessNumberEvent.DigitalBox};"));

        // Pin only the answer so the test can exercise both hints and a hit without guessing random digits.
        await host.ExecuteSqlAsync("UPDATE event_guess_number SET progress=json_set(progress,'$.Answer',55);", ct);
        var other = await Write(() => Get<IItemGrantDomainService>().GrantAllPersistentAsync(new(1), 490001874, 1, ct));
        var otherSlot = (ushort)A21InventoryLayout.ToGameSlot(Assert.Single(other.Items).Slot).Index;
        Assert.Equal(0, await UseAsync(player, otherSlot, ct));

        foreach (var digit in new[] { 0, 3, 5, 7 })
        {
            var grant = await Write(() => Get<IItemGrantDomainService>().GrantAllPersistentAsync(new(1), 490001902 + digit, 5, ct));
            var digitSlot = (ushort)A21InventoryLayout.ToGameSlot(Assert.Single(grant.Items).Slot).Index;
            var before = LatestState(player)[37..47].ToArray();
            var beforeUse = player.Frames.Count();
            Assert.Equal(1, await UseAsync(player, digitSlot, ct));
            Assert.Equal($"开出数字 {digit}",
                DigitNotice(Assert.Single(player.Frames.Skip(beforeUse), frame => frame.Is(0, 0x01F7))));
            for (var i = 1; i < 4; i++) Assert.Equal(1, await UseAsync(player, digitSlot, ct));
            before[digit] += 4;
            Assert.Equal(before, LatestState(player)[37..47].ToArray());
        }
        Assert.Equal(-2, ReplyResult(await SubmitAsync(player, 0, 0, ct)));
        Assert.Equal(-2, ReplyResult(await SubmitAsync(player, 0, 33, ct)));
        Assert.Equal(-1, ReplyResult(await SubmitAsync(player, 0, 77, ct)));
        Assert.Equal(new byte[] { 0, 2 }, await SubmitAsync(player, 0, 77, ct, player.LastOutboundSequence));
        Assert.Equal(new byte[] { 0, 2 }, await SubmitAsync(player, 0, 77, ct));
        Assert.Equal(3, await MailedAsync(490001874));
        Assert.Equal(55, ReplyResult(await SubmitAsync(player, 0, 55, ct)));
        Assert.Equal(1, await MailedAsync(490001891));
        Assert.Equal(3, await MailedAsync(490001872));
        Assert.Equal(new byte[] { 0, 2 }, await SubmitAsync(player, 0, 55, ct));
        Assert.Equal(0, ReplyResult(await SubmitAsync(player, 1, int.MinValue, ct)));
        Assert.Equal(new byte[] { 0, 2 }, await SubmitAsync(player, 1, 0, ct));
        Assert.Equal(1, await MailedAsync(490001892));
        Assert.Equal(4, BinaryPrimitives.ReadInt32LittleEndian(LatestState(player).AsSpan(29)));

        await player.SendAsync(3, [], ct);
        await player.ReadUntilAsync(f => f.Is(1, 3), ct);
        var ticket = await host.IssueTicketAsync(Login, ct);
        using var relog = await host.ConnectAsync("guess number relog", ct);
        await relog.LoginAsync(ticket.MId, ticket.Ticket, ct);
        await relog.SelectCharacterAsync(ct);
        await ReportTownAsync(relog, ct);
        Assert.Equal(1, BinaryPrimitives.ReadInt32LittleEndian(LatestState(relog).AsSpan(21)));
        clock.Utc = now.AddDays(1);
        Assert.Equal(new byte[] { 0, 2 }, await SubmitAsync(relog, 1, 0, ct));
        // A random box can still be opened when only one of the ten balances has capacity.
        await host.ExecuteSqlAsync("UPDATE event_guess_number SET progress=json_set(progress,'$.Digits','/////////wD//w==');", ct);
        Assert.Equal(1, await UseAsync(relog, boxSlot, ct));
        var cappedDigits = LatestState(relog)[37..47];
        Assert.Equal(1, cappedDigits[7]);
        Assert.Equal(9, cappedDigits.Count(value => value == byte.MaxValue));
        Assert.Equal(0, BinaryPrimitives.ReadInt32LittleEndian(LatestState(relog).AsSpan(13)));
        Assert.Equal(0, BinaryPrimitives.ReadInt32LittleEndian(LatestState(relog).AsSpan(21)));
        await host.ExecuteSqlAsync("UPDATE event_guess_number SET progress=json_set(progress,'$.Answer',55);", ct);
        Assert.Equal(55, ReplyResult(await SubmitAsync(relog, 0, 55, ct)));
        Assert.Equal(0, ReplyResult(await SubmitAsync(relog, 1, 0, ct)));
        Assert.Equal(2, await MailedAsync(490001892));

        // Seed only the season milestone counts to exercise thresholds without waiting for many game days.
        await host.ExecuteSqlAsync("UPDATE event_guess_number SET progress=json_set(progress,'$.TotalAttempts',99,'$.TotalWins',25);", ct);
        foreach (var (action, item) in new[] { (2, 490001876), (3, 490001877), (4, 490001878) })
        {
            Assert.Equal(0, ReplyResult(await SubmitAsync(relog, action, 0, ct)));
            Assert.Equal(new byte[] { 0, 2 }, await SubmitAsync(relog, action, 0, ct));
            Assert.Equal(1, await MailedAsync(item));
        }
        await relog.SendAsync(0x0007, [], ct);
        await relog.FenceAsync(ct);
        await relog.CreateCharacterAsync("GuessSecond", ct);
        await host.ExecuteSqlAsync($"UPDATE characters SET level={level}, exp={exp} WHERE character_id=2;", ct);
        await relog.SelectCharacterAsync(ct, rosterIndex: 1);
        await ReportTownAsync(relog, ct);
        Assert.Equal(25, BinaryPrimitives.ReadInt32LittleEndian(LatestState(relog).AsSpan(25)));
        Assert.Equal(new byte[] { 0, 2 }, await SubmitAsync(relog, 1, 0, ct));
        await Write(() => evt.ChangeAsync(new(EventId, 2, "disable"), "test", clock.Utc, ct));
        Assert.DoesNotContain(await DrawAsync(dropContext), drop => drop.ItemId == GuessNumberEvent.DigitalBox);
        Assert.Equal(new byte[] { 0, 2 }, await SubmitAsync(relog, 0, 55, ct));

        async Task<long> MailedAsync(int item) =>
            await ScalarAsync($"SELECT COALESCE(SUM(item_count),0) FROM mailbox_attachments WHERE item_template_id={item};");
        async Task<long> ScalarAsync(string sql) => Convert.ToInt64(Assert.Single(await host.QueryAsync(sql, ct))[0]);
    }

    private static string DigitNotice(WireFrame frame)
    {
        Assert.Equal(2, frame.Body[0]);
        Assert.Equal(frame.Body.Length - 5, BinaryPrimitives.ReadInt32LittleEndian(frame.Body[1..]));
        return Encoding.UTF8.GetString(frame.Body[5..]);
    }

    private static async Task<byte> UseAsync(WireClient player, ushort slot, CancellationToken ct, uint tail1 = 0, uint tail2 = 0)
    {
        byte[] body = [.. U16(slot), 0, .. U32(0), .. U32(150), .. U32(tail1), .. U32(tail2)];
        await player.SendAsync(ItemUse, body, ct);
        var reply = await player.ReadUntilAsync(f => f.Is(1, ItemUse), ct);
        await player.FenceAsync(ct);
        return reply.Body[0];
    }

    private static async Task<byte[]> SubmitAsync(WireClient player, int action, int guess, CancellationToken ct, ushort? replay = null)
    {
        byte[] body = [.. new byte[14], .. U32((uint)action), .. U32(unchecked((uint)guess))];
        await player.SendAsync(Guess, body, ct, replaySequence: replay);
        var result = await player.ReadUntilAsync(f => f.Is(1, Guess), ct);
        await player.FenceAsync(ct);
        return result.Body.ToArray();
    }

    private static int ReplyResult(byte[] body)
    {
        Assert.Equal(13, body.Length);
        Assert.Equal(1, body[0]);
        return BinaryPrimitives.ReadInt32LittleEndian(body.AsSpan(5));
    }

    private static byte[] LatestState(WireClient client)
    {
        var body = client.Frames.Last(f => f.Is(0, State)).Body.ToArray();
        Assert.Equal(165, body.Length);
        Assert.Equal(EventId, BinaryPrimitives.ReadInt32LittleEndian(body));
        Assert.Equal(1, body[4]);
        return body;
    }

    private static async Task ReportTownAsync(WireClient player, CancellationToken ct)
    {
        await player.SendAsync(0x0023, player.Frames.Last(f => f.Is(0, 0x0016)).Body[2..].ToArray(), ct);
        await player.FenceAsync(ct);
    }

    private sealed class GuessClock : TimeProvider
    {
        public DateTimeOffset Utc { get; set; } = CharacterizationHost.Now;
        public override DateTimeOffset GetUtcNow() => Utc;
    }
}
