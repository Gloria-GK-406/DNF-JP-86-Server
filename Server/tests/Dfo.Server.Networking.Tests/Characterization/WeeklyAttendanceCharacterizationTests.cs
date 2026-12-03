using System.Buffers.Binary;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Mail;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Networking.Tests.Characterization;

[Collection(CharacterizationCollection.Name)]
public sealed class WeeklyAttendanceCharacterizationTests
{
    private const int DungeonId = 144; // Redcrystal Forest.

    [PvfFact]
    public async Task Recommended_runs_unlock_one_weekly_reward_and_keep_progress_at_the_target()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var clock = new AttendanceClock();
        await using var server = await CharacterizationHost.StartAsync(new() { Clock = clock }, ct);
        var events = server.Services.GetRequiredService<IEventManagementDomainService>();
        async Task ChangeAsync(EventChange change) =>
            await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services,
                () => events.ChangeAsync(change, "test", clock.GetUtcNow(), ct)));

        var now = clock.GetUtcNow();
        await ChangeAsync(new(2208, 0, "configure", "Weekly attendance", "Attendance", "", "", "",
            now.AddDays(-1), now.AddDays(28)));
        await ChangeAsync(new(2208, 1, "enable"));
        var attendance = server.Services.GetRequiredService<IWeeklyAttendanceDomainService>();
        var settings = await attendance.SettingsAsync(ct);
        Assert.Equal(4, settings.RequiredClears);
        var reward = settings.WeeklyRewards[0];

        const string account = "weekly-attendance";
        var admission = server.Services.GetRequiredService<IDungeonAdmissionRuleService>();
        var definition = await admission.GetAsync(DungeonId, ct);
        Assert.NotNull(definition);
        var openingQuests = await admission.OrdinaryOpeningQuestsAsync(definition, ct);
        using var player = await server.EnterWorldAsync("attendance", account, "Attendance", ct,
            () => openingQuests.Count == 0 ? Task.CompletedTask : server.ExecuteSqlAsync($"""
                INSERT OR IGNORE INTO character_active_quests(character_id,slot,quest_id) VALUES(1,20,{openingQuests.Min()});
                """, ct));
        var character = new CharacterId(1);
        var runs = server.Services.GetRequiredService<IDungeonRunQueryDomainService>();
        AssertState(Assert.Single(player.Frames, frame => frame.Is(0, 0x042D)), 0, 0, false);
        Assert.Contains(player.Frames, frame => frame.Is(0, 0x006C)
            && frame.Body.IndexOf("total attendance check event/0/0"u8) >= 0);
        await player.MoveToSharedAreaAsync(ct);
        AssertState(await ClaimAsync(player, false, ct), 0, 0, false);
        for (uint count = 1; count <= 4; count++)
        {
            var before = player.Frames.Count();
            await CompleteRecommendedRunAsync(player, runs, character, ct, tryEarlySettlement: count == 1);
            var state = Assert.Single(player.Frames.Skip(before), frame => frame.Is(0, 0x042D));
            AssertState(state, 0, count, count == 4);
            if (count == 3)
                AssertState(await ClaimAsync(player, false, ct), 0, 3, false);
        }

        var beforeExtraClear = player.Frames.Count();
        await CompleteRecommendedRunAsync(player, runs, character, ct);
        Assert.DoesNotContain(player.Frames.Skip(beforeExtraClear), frame => frame.Is(0, 0x042D));
        AssertState(await ClaimAsync(player, true, ct), 1, 4, false);
        AssertState(await ClaimAsync(player, false, ct), 1, 4, false);
        var mailbox = TestUseCase.Mailbox(server.Services);
        var mail = Assert.Single(await mailbox.InboxAsync(character, ct));
        var attachment = Assert.Single(mail.Attachments);
        Assert.Equal(new MailAsset.Stackable(reward.ItemId, reward.Count), attachment.Asset);

        await player.SendAsync(0x0060, [], ct);
        Assert.Equal(1, (await player.ReadUntilAsync(frame => frame.Is(1, 0x0060), ct)).Body[0]);
        var inbox = await player.ReadUntilAsync(frame => frame.Is(0, 0x0061), ct);
        Assert.Equal(1, inbox.Body[0]);
        byte[] attachmentId = inbox.Body.Slice(2, sizeof(uint)).ToArray();
        await player.SendAsync(0x005F, attachmentId, ct);
        var taken = await player.ReadUntilAsync(frame => frame.Is(1, 0x005F), ct);
        byte[] expectedClaim = [1, .. attachmentId];
        Assert.Equal(expectedClaim, taken.Body.ToArray());
        await player.SendAsync(0x005F, attachmentId, ct);
        Assert.Equal(0, (await player.ReadUntilAsync(frame => frame.Is(1, 0x005F), ct)).Body[0]);
        var quantities = await server.QueryAsync($"""
            SELECT SUM(count) FROM item_slots
            WHERE owner_scope='character' AND owner_id=1 AND kind='template' AND id={reward.ItemId};
            """, ct);
        Assert.Equal((long)reward.Count, Assert.Single(Assert.Single(quantities)));

        player.Dispose();
        clock.AdvanceToNextWeek();
        var (mId, ticket) = await server.IssueTicketAsync(account, ct);
        using var nextWeek = await server.ConnectAsync("attendance-next-week", ct);
        await nextWeek.LoginAsync(mId, ticket, ct);
        await nextWeek.SelectCharacterAsync(ct);
        AssertState(Assert.Single(nextWeek.Frames, frame => frame.Is(0, 0x042D)), 1, 0, false);
        AssertState(await ClaimAsync(nextWeek, false, ct), 1, 0, false);
        await nextWeek.MoveToSharedAreaAsync(ct);
        var beforeNewWeekClear = nextWeek.Frames.Count();
        await CompleteRecommendedRunAsync(nextWeek, runs, character, ct);
        AssertState(Assert.Single(nextWeek.Frames.Skip(beforeNewWeekClear), frame => frame.Is(0, 0x042D)), 1, 1, false);
    }

    private static async Task CompleteRecommendedRunAsync(WireClient player, IDungeonRunQueryDomainService runs,
        CharacterId character, CancellationToken ct, bool tryEarlySettlement = false)
    {
        await player.SendAsync(0x000F, new byte[4], ct);
        await player.FenceAsync(ct);
        await player.SendAsync(0x0010, [.. CharacterizationSteps.U32(DungeonId), 0, 0, 0, 0xFF, 0xFF, 0, 0, 0, 0, 0, 0], ct);
        var entry = await player.ReadUntilAsync(frame => frame.Is(0, 0x001D) || frame.Is(1, 0x0010), ct);
        Assert.True(entry.Is(0, 0x001D), $"Dungeon {DungeonId} entry: {Convert.ToHexString(entry.Body)}");

        var result = Convert.FromHexString("0000000101000000000032320200000001000000000000002E6E0000302000002E6E0000483D0000090000000000000000EA8508F3");
        if (tryEarlySettlement)
        {
            var before = player.Frames.Count();
            await player.SendAsync(0x002E, result, ct);
            await player.FenceAsync(ct);
            Assert.DoesNotContain(player.Frames.Skip(before), frame => frame.Is(0, 0x0023) || frame.Is(0, 0x042D));
        }

        var layout = Assert.IsType<DungeonRunState>(runs.Find(character)).Layout;
        foreach (var cell in RouteToBoss(layout))
        {
            var run = Assert.IsType<DungeonRunState>(runs.Find(character));
            if (run.CurrentCell != cell)
            {
                await player.SendAsync(0x002D, [cell.X, cell.Y, 0, 0, 0, 0, 0, 0, 0, 0], ct);
                await player.FenceAsync(ct);
                run = Assert.IsType<DungeonRunState>(runs.Find(character));
                Assert.Equal(cell, run.CurrentCell);
            }
            await player.SendAsync(0x0025, new byte[8], ct);
            await player.FenceAsync(ct);
            foreach (var actor in run.CurrentCellState.Actors.Where(actor => actor.IsMonster && !actor.IsDead))
            {
                var death = new byte[62];
                BinaryPrimitives.WriteUInt32LittleEndian(death, actor.Sequence);
                BinaryPrimitives.WriteUInt16LittleEndian(death.AsSpan(4), player.WireUserId);
                await player.SendAsync(0x0027, death, ct);
            }
            await player.FenceAsync(ct);
        }

        var clear = Assert.IsType<DungeonRunState>(runs.Find(character));
        Assert.True(clear.ClearOpen);
        await player.SendAsync(0x002E, result, ct);
        await player.ReadUntilAsync(frame => frame.Is(0, 0x0023), ct);
        Assert.True(runs.Find(character)?.IsSettled);
        await player.SendAsync(0x002E, result, ct);
        await player.FenceAsync(ct);
        await player.SendAsync(0x0048, [1, 2], ct);
        await player.ReadUntilAsync(frame => frame.Is(1, 0x0048), ct);
        await player.FenceAsync(ct);
        Assert.Null(runs.Find(character));
    }

    private static IReadOnlyList<MazeCell> RouteToBoss(DungeonLayout layout)
    {
        var routes = new Queue<MazeCell[]>();
        routes.Enqueue([layout.StartCell]);
        var visited = new HashSet<MazeCell> { layout.StartCell };
        while (routes.TryDequeue(out var route))
        {
            var cell = route[^1];
            if (cell == layout.BossCell)
                return route;
            foreach (var next in layout.Cells.Keys.Where(next => layout.CanTraverse(cell, next) && visited.Add(next)))
                routes.Enqueue([.. route, next]);
        }
        throw new InvalidOperationException("No route to the attendance test dungeon boss.");
    }

    private static async Task<WireFrame> ClaimAsync(WireClient player, bool succeeds, CancellationToken ct)
    {
        await player.SendAsync(0x0441, new byte[14], ct);
        var response = await player.ReadUntilAsync(frame => frame.Is(1, 0x0441), ct);
        Assert.Equal(succeeds ? 0u : 1u, BinaryPrimitives.ReadUInt32LittleEndian(response.Body));
        return await player.ReadUntilAsync(frame => frame.Is(0, 0x042D), ct);
    }

    private static void AssertState(WireFrame state, uint signed, uint clears, bool canClaim)
    {
        Assert.Equal(450, state.Body.Length);
        Assert.Equal(signed, BinaryPrimitives.ReadUInt32LittleEndian(state.Body[4..]));
        Assert.Equal(clears, BinaryPrimitives.ReadUInt32LittleEndian(state.Body[0x1B0..]));
        Assert.Equal(canClaim ? 1 : 0, state.Body[0x1C0]);
    }

    private sealed class AttendanceClock : TimeProvider
    {
        private long ticks = new DateTimeOffset(2026, 8, 16, 21, 59, 59, TimeSpan.Zero).UtcTicks;

        public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref ticks), TimeSpan.Zero);

        public void AdvanceToNextWeek() => Interlocked.Add(ref ticks, TimeSpan.TicksPerSecond);
    }
}
