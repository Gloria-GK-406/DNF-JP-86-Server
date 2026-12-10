using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Networking.Tests.Characterization;

[Collection(CharacterizationCollection.Name)]
public sealed class DiceBoardWireTests
{
    [PvfFact]
    public async Task Town_chat_rolls_a_full_lap_and_pays_once_with_persistent_account_progress()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var clock = new DiceClock { Now = new(2026, 8, 13, 21, 59, 0, TimeSpan.Zero) };
        await using var server = await CharacterizationHost.StartAsync(new() { Clock = clock }, ct);
        using var player = await server.EnterWorldAsync("dice-player", "dice", "DicePlayer", ct);
        using var observer = await server.EnterWorldAsync("dice-observer", "dice-other", "DiceOther", ct);
        await player.MoveToSharedAreaAsync(ct);
        await observer.MoveToSharedAreaAsync(ct);
        Assert.Contains("Event closed", await ChatAsync(player, "!dice", ct));
        Assert.Empty(await server.QueryAsync("SELECT account_id FROM event_dice_board;", ct));

        var events = server.Services.GetRequiredService<IEventManagementDomainService>();
        var eventId = (await events.ListAsync(clock.Now, ct)).Entries.Single(e => e.Type == "dice-board").EventId;
        await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, async () =>
        {
            await events.ChangeAsync(new EventChange(eventId, 0, "configure", Title: "Dice Board", ShortName: "Dice",
                Description: "", StartNotice: "", EndNotice: "", StartsAt: clock.Now.AddHours(-1), EndsAt: clock.Now.AddHours(1),
                Parameters: JsonSerializer.SerializeToElement(new { tileGold = 0, lapGold = 310 })), "fixture", clock.Now, ct);
            await events.ChangeAsync(new EventChange(eventId, 1, "enable"), "fixture", clock.Now, ct);
        }));

        var initial = await ChatAsync(player, "!dice", ct);
        Assert.Contains("Board: S", initial);
        Assert.Contains("spot 0/27 | laps 0 | rolls 2", initial);
        Assert.Contains("Turn expired", await ChatAsync(player, "!dice roll wrong", ct));

        var firstCommand = RollCommand(initial);
        var current = await ChatAsync(player, firstCommand, ct);
        Assert.Contains("Rolled", current);
        var landedOnRollAgain = current.Contains("spot 7/27", StringComparison.Ordinal);
        var remaining = landedOnRollAgain ? 2 : 1;
        Assert.Equal(landedOnRollAgain, current.Contains("Extra roll +1", StringComparison.Ordinal));
        Assert.Contains($"rolls {remaining}", current);
        var sequence = player.LastOutboundSequence;
        var frameCount = player.Frames.Count();
        await SendAsync(player, firstCommand, ct, sequence);
        await player.FenceAsync(ct);
        Assert.DoesNotContain(player.Frames.Skip(frameCount), IsDiceLine);
        Assert.Contains("Turn expired", await ChatAsync(player, firstCommand, ct));
        Assert.Contains("Board closed", await ChatAsync(player, "!dice leave", ct));
        current = await ChatAsync(player, "!dice", ct);
        Assert.DoesNotContain("+ bonus", current);
        Assert.Contains($"rolls {remaining}", current);

        var fatigue = server.Services.GetRequiredService<ICharacterFatigueDomainService>();
        var character = new CharacterId(player.WireUserId);
        await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services,
            () => fatigue.SpendAsync(character, 90, ct)));
        current = await ChatAsync(player, "!dice", ct);
        Assert.Contains($"rolls {remaining + 6}", current);
        var paidLaps = 0;
        for (var attempt = 0; attempt < 64; attempt++)
        {
            var command = RollCommand(current);
            current = await ChatAsync(player, command, ct);
            if (current.Contains("No rolls", StringComparison.Ordinal)) break;
            Assert.Contains("Rolled", current);
            if (!current.Contains("Lap completed", StringComparison.Ordinal)) continue;
            paidLaps++;
            Assert.Contains("Mailed 310 gold", current);
            Assert.Contains("Turn expired", await ChatAsync(player, command, ct));
        }
        Assert.Contains("No rolls", current);
        Assert.True(paidLaps >= 1);
        var totals = Assert.Single(await server.QueryAsync("""
            SELECT COUNT(*), SUM(a.gold_amount), MAX(m.receiver_character_id)
            FROM mailbox_messages m JOIN mailbox_attachments a USING(message_id)
            WHERE m.delivery_key LIKE 'dice-board:%';
            """, ct));
        Assert.Equal(new object[] { (long)paidLaps, (long)paidLaps * 310, (long)character.Value }, totals);

        await SendAsync(player, "ordinary area chat", ct);
        await observer.ReadUntilAsync(f => f.Is(0, 0x000C) && f.Body.Length >= 8 && f.Body[8..].SequenceEqual("ordinary area chat"u8), ct);
        Assert.DoesNotContain(observer.Frames, IsDiceLine);
        Assert.Contains("spot 0/27 | laps 0 | rolls 2", await ChatAsync(observer, "!dice", ct));

        var fields = current.Split(" | ", StringSplitOptions.None);
        var (mId, ticket) = await server.IssueTicketAsync("dice", ct);
        using var second = await server.ConnectAsync("dice-same-account", ct);
        await second.LoginAsync(mId, ticket, ct);
        await second.CreateCharacterAsync("DiceSecond", ct);
        await second.SelectCharacterAsync(ct, rosterIndex: 1);
        await second.MoveToSharedAreaAsync(ct);
        Assert.NotEqual(player.WireUserId, second.WireUserId);
        Assert.Contains($"{fields[1]} | laps {paidLaps} | rolls 0", await ChatAsync(second, "!dice", ct));

        clock.Now = clock.Now.AddMinutes(1);
        var reset = await ChatAsync(second, "!dice", ct);
        Assert.Contains($"{fields[1]} | laps {paidLaps} | rolls 2", reset);
        Assert.Contains("Turn expired", await ChatAsync(second, RollCommand(current), ct));

        var sessions = server.Services.GetRequiredService<ISelectedSessionDomainService>();
        var online = server.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>();
        await TestGameplay.RunAsync(server.Services, () =>
        {
            var selected = Assert.IsType<Dfo.Server.Data.World.SelectedSessionIdentity>(sessions.FindByWireUserId(second.WireUserId));
            Assert.NotNull(online.LeaveTown(selected, TownAreaDepartureReason.DungeonSelection));
            return Task.CompletedTask;
        });
        Assert.Contains("Enter town", await ChatAsync(second, RollCommand(reset), ct));
    }

    [PvfFact]
    public async Task Native_board_opens_and_rolls_with_the_same_saved_progress_and_replay_guard()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var clock = new DiceClock { Now = new(2026, 8, 14, 1, 0, 0, TimeSpan.Zero) };
        await using var server = await CharacterizationHost.StartAsync(new() { Clock = clock }, ct);
        var events = server.Services.GetRequiredService<IEventManagementDomainService>();
        var eventId = (await events.ListAsync(clock.Now, ct)).Entries.Single(entry => entry.Type == "dice-board").EventId;
        await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, async () =>
        {
            await events.ChangeAsync(new EventChange(eventId, 0, "configure", Title: "Native Dice Board",
                ShortName: "Dice", Description: "", StartNotice: "", EndNotice: "",
                StartsAt: clock.Now.AddHours(-1), EndsAt: clock.Now.AddHours(1),
                Parameters: JsonSerializer.SerializeToElement(new { tileGold = 0, lapGold = 310 })), "fixture", clock.Now, ct);
            await events.ChangeAsync(new EventChange(eventId, 1, "enable"), "fixture", clock.Now, ct);
        }));

        using var player = await server.EnterWorldAsync("native-dice", "native-dice", "NativeDice", ct);
        await player.MoveToSharedAreaAsync(ct);
        var calendar = Assert.Single(player.Frames, frame => frame.Is(0, 0x006C)
            && frame.Body.IndexOf("Native Dice Board"u8) >= 0);
        Assert.True(calendar.Body.IndexOf("!dice open"u8) >= 0);
        // Identity-only EVENT_INFO row: id 145, reserved/dstring lengths and detail flag all zero.
        Assert.True(calendar.Body.IndexOf(new byte[] { 0x91, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }) >= 0);

        await SendAsync(player, "!dice open", ct);
        var opened = await player.ReadUntilAsync(frame => frame.Is(1, 0x0276), ct);
        Assert.Equal(new byte[] { 1, 0, 0, 2, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, opened.Body.ToArray());

        var sessions = server.Services.GetRequiredService<ISelectedSessionDomainService>();
        var store = server.Services.GetRequiredService<IDiceBoardPersistence>();
        var owner = Assert.IsType<SelectedSessionIdentity>(sessions.FindByWireUserId(player.WireUserId));
        await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services, async () =>
        {
            var saved = Assert.IsType<DiceBoardProgress>(await store.ReadAsync(owner.AccountId, "initial", ct));
            await store.SaveAsync(owner.AccountId, "initial", saved with { Position = 26, Laps = 1 }, ct);
        }));

        await player.SendAsync(0x0276, [], ct);
        var before = await player.ReadUntilAsync(frame => frame.Is(1, 0x0276), ct);
        Assert.Equal(26, BinaryPrimitives.ReadUInt16LittleEndian(before.Body[7..]));
        Assert.Equal(1u, BinaryPrimitives.ReadUInt32LittleEndian(before.Body[13..]));

        var beforeMalformed = player.Frames.Count();
        await player.SendAsync(0x0277, [0, 0], ct);
        await player.FenceAsync(ct);
        Assert.DoesNotContain(player.Frames.Skip(beforeMalformed), frame => frame.Is(1, 0x0277));

        byte[] rollRequest = [2];
        await player.SendAsync(0x0277, rollRequest, ct);
        var roll = await player.ReadUntilAsync(frame => frame.Is(1, 0x0277), ct);
        Assert.Equal(9, roll.Body.Length);
        Assert.Equal(1, roll.Body[0]);
        Assert.InRange(roll.Body[1], 1, 6);
        Assert.InRange(roll.Body[2], 1, 6);
        var landing = (26 + roll.Body[1] + roll.Body[2]) % 28;
        var position = landing == 4 ? 21 : landing;
        var remaining = landing == 7 ? 2 : 1;
        Assert.Equal(remaining, BinaryPrimitives.ReadUInt16LittleEndian(roll.Body[3..]));
        Assert.Equal(2u, BinaryPrimitives.ReadUInt32LittleEndian(roll.Body[5..]));

        var sequence = player.LastOutboundSequence;
        var frameCount = player.Frames.Count();
        await player.SendAsync(0x0277, rollRequest, ct, replaySequence: sequence);
        await player.FenceAsync(ct);
        Assert.DoesNotContain(player.Frames.Skip(frameCount), frame => frame.Is(1, 0x0277));

        await player.SendAsync(0x0282, [], ct);
        await player.SendAsync(0x0276, [], ct);
        var reopened = await player.ReadUntilAsync(frame => frame.Is(1, 0x0276), ct);
        Assert.Equal(position, BinaryPrimitives.ReadUInt16LittleEndian(reopened.Body[7..]));
        Assert.Equal(2u, BinaryPrimitives.ReadUInt32LittleEndian(reopened.Body[13..]));
        var view = await ChatAsync(player, "!dice", ct);
        Assert.Contains($"spot {position}/27 | laps 2 | rolls {remaining}", view);
        Assert.DoesNotContain("+ bonus", view);
        var mail = Assert.Single(await server.QueryAsync("""
            SELECT a.gold_amount, m.receiver_character_id FROM mailbox_messages m
            JOIN mailbox_attachments a USING(message_id) WHERE m.delivery_key LIKE 'dice-board:%';
            """, ct));
        Assert.Equal(new object[] { 310L, (long)player.WireUserId }, mail);
    }

    private static string RollCommand(string line)
    {
        var match = Regex.Match(line, @"!dice roll [0-9]+\.[0-9]+\.[0-9]+$");
        Assert.True(match.Success, line);
        return match.Value;
    }

    private static async Task<string> ChatAsync(WireClient client, string text, CancellationToken ct)
    {
        await SendAsync(client, text, ct);
        return Encoding.ASCII.GetString((await client.ReadUntilAsync(IsDiceLine, ct)).Body[8..]);
    }

    private static Task SendAsync(WireClient client, string text, CancellationToken ct, ushort? replay = null) =>
        client.SendAsync(0x0011, [3, 0, 0, 0, 0, 0, 0, .. WireClient.DStrings(text)], ct, replaySequence: replay);

    private static bool IsDiceLine(WireFrame frame) =>
        frame.Is(0, 0x000C) && frame.Body.Length >= 14 && frame.Body[8..].StartsWith("[Dice]"u8);

    private sealed class DiceClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; }
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
