using System.Buffers.Binary;
using Dfo.Server.Abstractions.DomainEvents;
using System.Text;
using System.Text.Json;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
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
            Settings = new Dictionary<string, string?> { ["Bingo:EnableTownNpc"] = "true" },
        }, ct);
        var events = server.Services.GetRequiredService<IEventManagementDomainService>();
        var domainEvents = server.Services.GetRequiredService<IEventService>();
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
        await player.SendAsync(0x0024, inside, ct);

        Assert.Equal(2, (await player.ReadUntilAsync(IsBingoNpc, ct)).Body[0]);
        await SetAsync(new(9696, revision, "enable"));
        Assert.True(HasBingoCalendar(await player.ReadUntilAsync(IsEventInfo, ct)));
        Assert.Equal(2, (await player.ReadUntilAsync(IsBingoNpc, ct)).Body[0]);
        Assert.Equal(1, (await player.ReadUntilAsync(IsBingoNpc, ct)).Body[0]);
        await SetAsync(new(9696, revision, "disable"));
        Assert.False(HasBingoCalendar(await player.ReadUntilAsync(IsEventInfo, ct)));
        Assert.Equal(2, (await player.ReadUntilAsync(IsBingoNpc, ct)).Body[0]);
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
        && frame.Body[5..].IndexOf("[map]2 0[/map][npc]3022 "u8) == 0;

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

    private static async Task SettleAsync(CharacterizationHost server, WireClient player, DateTimeOffset now,
        bool practice, CancellationToken ct)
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
        await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, () =>
            ValueTask.FromResult(runs.PreparePartyEntry([new(new(1), character, 0, true)], layout, 0,
                new DungeonCellSeed(cell, 4801, 1, [], []), runId, now))));
        await TestGameplay.RunAsync(server.Services, () =>
        {
            Assert.NotNull(settlement.TryOpenClear(character, runId, 0));
            return Task.CompletedTask;
        });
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
