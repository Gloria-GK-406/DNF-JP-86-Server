using System.Buffers.Binary;
using System.Text;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Networking.Tests.Characterization;

[Collection(CharacterizationCollection.Name)]
public sealed class TerraRaceWireTests
{
    private const int DungeonId = 3524;
    private const int TicketItem = 10004114;
    private const int RewardItem = 10000704;
    private const string EntrancePlacement = "[map]2 0[/map][npc]207 `left` 544 200 0[/npc]";
    private static readonly byte[] ResultRequest = [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 80];

    [PvfFact]
    public async Task Town_entry_load_all_nine_targets_and_settlement_publish_one_best_result_and_one_first_clear_reward()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var clock = new RaceClock();
        await using var server = await CharacterizationHost.StartAsync(new()
        {
            Clock = clock,
            Settings = new Dictionary<string, string?>
            {
                ["TerraRace:EnableTownNpc"] = "true",
                ["TerraRace:EntryItem"] = TicketItem.ToString(),
                ["TerraRace:RewardItem"] = RewardItem.ToString(),
            },
        }, ct);

        var progress = server.Services.GetRequiredService<IExperienceRuleService>().CharacterScale().ExperienceForLevel(86);
        using var racer = await server.EnterWorldAsync("terra", "terra-racer", "TerraRunner", ct,
            () => server.ExecuteSqlAsync($"UPDATE characters SET level=86, exp={progress}, tutorial_completed=1, last_inn_town_id=2 WHERE character_id=1;", ct));
        var runs = server.Services.GetRequiredService<IDungeonRunQueryDomainService>();
        DungeonRunState? Current() => runs.Find(new CharacterId(racer.WireUserId));

        Assert.Equal(new byte[] { 2 }, EntranceOperations(racer.Frames));
        Assert.DoesNotContain(racer.Frames, frame => IsRemaining(frame, 0x049A, 0) || IsRemaining(frame, 0x0227, 0));
        Assert.DoesNotContain(racer.Frames, frame => frame.Is(0, 0x0222));
        Assert.Equal(new byte[] { 0, 0 }, (await RankAsync()).Body.ToArray());
        await AssertRefusedAsync();
        await ReturnToTownAsync();

        var events = server.Services.GetRequiredService<IEventManagementDomainService>();
        var at = clock.GetUtcNow();
        await ChangeAndAssertEntranceAsync(Configure(0, "configure"), 0);
        var beforeEnable = racer.Frames.Count();
        await ChangeAndAssertEntranceAsync(new(0x8B, 1, "enable"), 1);
        AssertRemaining(racer.Frames.Skip(beforeEnable), 1);
        Assert.Equal(new byte[] { 0, 0 }, (await RankAsync()).Body.ToArray());

        Assert.Empty(await server.QueryAsync($"SELECT count FROM item_slots WHERE owner_id=1 AND id={TicketItem};", ct));
        await AssertRefusedAsync();
        await ReturnToTownAsync();
        Assert.Empty(await AdmissionsAsync());

        await SeedTicketAsync();
        await OpenAndSelectAsync();
        Assert.NotNull(Current());
        Assert.Empty(await server.QueryAsync($"SELECT count FROM item_slots WHERE owner_id=1 AND id={TicketItem};", ct));
        var beforeReturn = racer.Frames.Count();
        await ReturnToTownAsync();
        Assert.Equal(new byte[] { 2, 1 }, EntranceOperations(racer.Frames.Skip(beforeReturn)));
        AssertRemaining(racer.Frames.Skip(beforeReturn), 0);
        Assert.Empty(await server.QueryAsync("SELECT elapsed_ms FROM terra_race_best;", ct));

        await SeedTicketAsync();
        await AssertRefusedAsync();
        await ReturnToTownAsync();
        Assert.Single(await AdmissionsAsync());
        Assert.Equal(1L, Assert.Single(await server.QueryAsync(
            $"SELECT count FROM item_slots WHERE owner_id=1 AND id={TicketItem};", ct))[0]);

        var activity = server.Services.GetRequiredService<ITerraRaceDomainService>();
        var reset = server.Services.GetRequiredService<Dfo.Server.Abstractions.Configuration.IDailyResetRuleService>();
        var nextDay = reset.PeriodStart(clock.GetUtcNow()).AddDays(1);
        Assert.Equal(0, await activity.ReadRemainingEntriesAsync(new(1), nextDay.AddTicks(-1), ct));
        Assert.Equal(1, await activity.ReadRemainingEntriesAsync(new(1), nextDay, ct));
        await racer.FenceAsync(ct);
        var beforeReset = racer.Frames.Count();
        clock.Advance(nextDay - clock.GetUtcNow());
        await racer.ReadUntilAsync(frame => IsRemaining(frame, 0x049A, 1), ct);
        await racer.ReadUntilAsync(frame => IsRemaining(frame, 0x0227, 1), ct);
        AssertRemaining(racer.Frames.Skip(beforeReset), 1);

        await RaceAsync(TimeSpan.FromSeconds(190), checkEarlyResult: true, seedTicket: false);
        Assert.Empty(await server.QueryAsync("SELECT elapsed_ms FROM terra_race_best;", ct));
        Assert.Contains(racer.Frames, frame => NoticeContains(frame, "超过限时"));
        await ReturnToTownAsync();

        clock.Advance(TimeSpan.FromDays(1));
        await RaceAsync(TimeSpan.FromSeconds(20));
        Assert.Equal(20000L, Assert.Single(await server.QueryAsync("SELECT elapsed_ms FROM terra_race_best;", ct))[0]);
        Assert.Single(await RewardMailsAsync());
        var board = await RankAsync();
        Assert.Equal(16, board.Body.Length);
        Assert.Equal(1, board.Body[0]);
        Assert.Equal(1, board.Body[6]);
        Assert.Equal(20000u, BinaryPrimitives.ReadUInt32LittleEndian(board.Body[12..]));
        Assert.Contains(racer.Frames, frame => NoticeContains(frame, "TerraRunner"));

        await racer.SendAsync(0x002E, ResultRequest, ct);
        await racer.FenceAsync(ct);
        Assert.Single(await RewardMailsAsync());
        await ReturnToTownAsync();

        await racer.SendAsync(0x0060, [], ct);
        Assert.Equal(1, (await racer.ReadUntilAsync(frame => frame.Is(1, 0x0060), ct)).Body[0]);
        var attachment = Assert.IsType<long>(Assert.Single(await server.QueryAsync(
            $"SELECT attachment_id FROM mailbox_attachments WHERE item_template_id={RewardItem};", ct))[0]);
        var claim = CharacterizationSteps.U32(checked((uint)attachment + 0x40000000u));
        await racer.SendAsync(0x005F, claim, ct);
        Assert.Equal(1, (await racer.ReadUntilAsync(frame => frame.Is(1, 0x005F), ct)).Body[0]);
        await racer.SendAsync(0x005F, claim, ct);
        Assert.Equal(0, (await racer.ReadUntilAsync(frame => frame.Is(1, 0x005F), ct)).Body[0]);
        Assert.Equal(1L, Assert.Single(await server.QueryAsync(
            $"SELECT SUM(count) FROM item_slots WHERE owner_scope='character' AND owner_id=1 AND id={RewardItem};", ct))[0]);

        using (var viewer = await server.EnterWorldAsync("terra-viewer", "terra-viewer", "TerraViewer", ct))
        {
            Assert.Contains(viewer.Frames, frame => frame.Is(0, 0x0222) && frame.Body.SequenceEqual(new byte[] { 1 }));
            await viewer.SendAsync(0x0268, [], ct);
            await viewer.FenceAsync(ct);
            Assert.Contains(viewer.Frames, frame => NoticeContains(frame, "TerraRunner"));
            Assert.Contains(viewer.Frames, frame => NoticeContains(frame, "尚无个人成绩"));
        }

        clock.Advance(TimeSpan.FromDays(1));
        await RaceAsync(TimeSpan.FromSeconds(12));
        Assert.Equal(12000L, Assert.Single(await server.QueryAsync("SELECT elapsed_ms FROM terra_race_best;", ct))[0]);
        Assert.Single(await RewardMailsAsync());
        await ReturnToTownAsync();

        var before = racer.Frames.Count();
        await racer.SendAsync(0x0268, [1], ct);
        await racer.FenceAsync(ct);
        Assert.DoesNotContain(racer.Frames.Skip(before), frame => frame.Is(0, 0x0225));
        await ChangeAndAssertEntranceAsync(new(0x8B, 2, "disable"), 0);
        AssertRemaining(racer.Frames.Skip(before), 0);
        Assert.Equal(new byte[] { 0, 0 }, (await RankAsync()).Body.ToArray());
        await AssertRefusedAsync();
        await ReturnToTownAsync();
        await ChangeAndAssertEntranceAsync(Configure(3, "new-season"), 0);
        await ChangeAndAssertEntranceAsync(new(0x8B, 4, "enable"), 1);
        Assert.Equal(new byte[] { 0, 0 }, (await RankAsync()).Body.ToArray());
        Assert.Single(await server.QueryAsync("SELECT elapsed_ms FROM terra_race_best;", ct));

        EventChange Configure(long revision, string action) => new(0x8B, revision, action, "Terra race", "Terra",
            "", "", "", at.AddMinutes(-1), at.AddDays(7));

        async Task RaceAsync(TimeSpan elapsed, bool checkEarlyResult = false, bool seedTicket = true)
        {
            if (seedTicket) await SeedTicketAsync();
            await OpenAndSelectAsync();
            var run = Assert.IsType<DungeonRunState>(Current());
            Assert.IsType<DungeonRunMode.TerraRace>(run.Layout.Mode);
            Assert.Equal(11016, run.CurrentRoomMapId);
            await racer.SendAsync(0x0025, new byte[8], ct);
            await racer.FenceAsync(ct);
            var targets = run.CurrentCellState.Actors.Where(actor => actor.Actor.Code is >= 64707 and <= 64715)
                .OrderBy(actor => actor.Actor.Code).ToArray();
            Assert.Equal(9, targets.Length);
            clock.Advance(elapsed);
            if (checkEarlyResult)
            {
                await KillAsync(targets[8].Sequence);
                await racer.FenceAsync(ct);
                Assert.Empty(Current()!.Kills);
            }
            foreach (var target in targets.Take(8))
                await KillAsync(target.Sequence);
            await racer.FenceAsync(ct);
            Assert.False(Current()!.ClearOpen);
            if (checkEarlyResult)
            {
                await racer.SendAsync(0x002E, ResultRequest, ct);
                await KillAsync(targets[0].Sequence);
                await racer.FenceAsync(ct);
                Assert.Equal(8, Current()!.Kills.Length);
                Assert.Empty(await server.QueryAsync("SELECT elapsed_ms FROM terra_race_best;", ct));
            }
            await KillAsync(targets[8].Sequence);
            await racer.FenceAsync(ct);
            Assert.True(Current()!.ClearOpen);
            await racer.SendAsync(0x002E, ResultRequest, ct);
            await racer.FenceAsync(ct);
            Assert.True(Current()!.IsSettled);

            var gold = await CarriedGoldAsync();
            var beforeScroll = racer.Frames.Count();
            await racer.SendAsync(0x0045, [], ct);
            await racer.FenceAsync(ct);
            var layoutFrames = racer.Frames.Skip(beforeScroll);
            Assert.Contains(layoutFrames, frame => frame.Is(1, 0x0045));
            Assert.Contains(layoutFrames, frame => frame.Is(1, 0x0046));
            await racer.SendAsync(0x0047, [1, 0], ct);
            await racer.ReadUntilAsync(frame => frame.Is(1, 0x0047), ct);
            var cards = Assert.IsType<ClearRewardCardSet>(Current()!.ClearRewardCards);
            Assert.True(cards.IsClaimed(ClearRewardCardKind.Free, 0));
            Assert.Equal(4, cards.Free.Slots.Count);
            Assert.All(cards.Free.Slots, slot => Assert.Null(slot.Item));
            Assert.Empty(cards.Paid.Slots);
            Assert.Null(cards.BlackDiamond);
            Assert.Equal(gold, await CarriedGoldAsync());
        }

        async Task OpenAndSelectAsync()
        {
            await racer.SendAsync(0x000F, CharacterizationSteps.U32(DungeonId), ct);
            await racer.FenceAsync(ct);
            await racer.SendAsync(0x0010, [.. CharacterizationSteps.U32(DungeonId), 0, 0, 0, 0xFF, 0xFF, 0, 0, 0, 0, 0, 0], ct);
            await racer.FenceAsync(ct);
        }

        async Task AssertRefusedAsync()
        {
            var first = racer.Frames.Count();
            await OpenAndSelectAsync();
            var refusal = Assert.Single(racer.Frames.Skip(first), frame => frame.Is(1, 0x0010));
            Assert.Equal(0, refusal.Body[0]);
            Assert.Null(Current());
        }

        async Task ReturnToTownAsync()
        {
            var exit = Current() is null ? (ushort)0x0084 : (ushort)0x002A;
            await racer.SendAsync(exit, [], ct);
            await racer.FenceAsync(ct);
            Assert.True(Current() is null, $"Run still active after CMD 0x{exit:X4}.");
        }

        Task KillAsync(ushort sequence)
        {
            var frame = new byte[62];
            BinaryPrimitives.WriteUInt32LittleEndian(frame, sequence);
            BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(4), racer.WireUserId);
            return racer.SendAsync(0x0027, frame, ct);
        }

        async Task<WireFrame> RankAsync()
        {
            await racer.SendAsync(0x0268, [], ct);
            return await racer.ReadUntilAsync(frame => frame.Is(0, 0x0225), ct);
        }

        Task ChangeAsync(EventChange change) => TestGameplay.RunAsync(server.Services, () =>
            TestUseCase.RunAsync(server.Services, async () =>
            {
                var result = await events.ChangeAsync(change, "race-test", clock.GetUtcNow(), ct);
                await server.Services.GetRequiredService<IEventService>().EnqueueAsync(
                    new ManagedEventConfigurationChanged(change.EventId, result.Entries.Single(e => e.EventId == change.EventId).Revision), ct);
            }));

        async Task ChangeAndAssertEntranceAsync(EventChange change, byte expected)
        {
            var first = racer.Frames.Count();
            await ChangeAsync(change);
            await racer.ReadUntilAsync(frame => frame.Is(0, 0x0222) && frame.Body.SequenceEqual(new byte[] { expected }), ct);
            await racer.ReadUntilAsync(frame => IsEntrancePlacement(frame) && frame.Body[0] == (expected == 1 ? 1 : 2), ct);
            await racer.FenceAsync(ct);
            Assert.Equal(expected == 1 ? new byte[] { 2, 1 } : new byte[] { 2 },
                EntranceOperations(racer.Frames.Skip(first)));
        }

        Task SeedTicketAsync()
        {
            var items = server.Services.GetRequiredService<IItemDeliveryDomainService>();
            return TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, async () =>
            {
                var delivered = await items.GrantToInventoryAsync(new(1), new(racer.WireUserId), [new(TicketItem, 1)],
                    "terra-race-fixture", ct, mailOverflow: false, ItemDeliveryOptions.FullInventory);
                Assert.Single(delivered.Inventory);
                return true;
            }));
        }

        async Task<long> CarriedGoldAsync() => Assert.IsType<long>(Assert.Single(await server.QueryAsync(
            "SELECT carried_gold FROM character_stats WHERE character_id=1;", ct))[0]);

        Task<IReadOnlyList<object?[]>> AdmissionsAsync() => server.QueryAsync(
            $"SELECT season_id FROM event_consumed_runs WHERE event_id={DungeonId} AND account_id=1;", ct);

        Task<IReadOnlyList<object?[]>> RewardMailsAsync() => server.QueryAsync(
            $"SELECT item_count FROM mailbox_attachments WHERE item_template_id={RewardItem};", ct);
    }

    private static bool IsRemaining(WireFrame frame, ushort type, byte count) =>
        frame.Is(0, type) && frame.Body.Length == 5
        && BinaryPrimitives.ReadInt32LittleEndian(frame.Body) == DungeonId && frame.Body[4] == count;

    private static void AssertRemaining(IEnumerable<WireFrame> frames, byte expected)
    {
        Assert.Contains(frames, frame => IsRemaining(frame, 0x049A, expected));
        Assert.Contains(frames, frame => IsRemaining(frame, 0x0227, expected));
    }

    private static bool IsEntrancePlacement(WireFrame frame) => frame.Is(0, 0x027F) && frame.Body.Length > 5
        && Encoding.ASCII.GetString(frame.Body[5..]) == EntrancePlacement;

    private static byte[] EntranceOperations(IEnumerable<WireFrame> frames) =>
        frames.Where(IsEntrancePlacement).Select(frame => frame.Body[0]).ToArray();

    private static bool NoticeContains(WireFrame frame, string text) =>
        frame.Is(0, 0x01F7) && frame.Body.Length >= 5 && Encoding.UTF8.GetString(frame.Body[5..]).Contains(text);

    private sealed class RaceClock : TimeProvider
    {
        private long ticks = CharacterizationHost.Now.UtcTicks;
        public void Advance(TimeSpan elapsed) => Interlocked.Add(ref ticks, elapsed.Ticks);
        public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref ticks), TimeSpan.Zero);
    }
}
