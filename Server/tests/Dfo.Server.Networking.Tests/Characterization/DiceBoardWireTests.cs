using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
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
        Assert.Contains("spot 0/11 | laps 0 | rolls 2", initial);
        Assert.Contains("Turn expired", await ChatAsync(player, "!dice roll wrong", ct));

        var firstCommand = RollCommand(initial);
        var current = await ChatAsync(player, firstCommand, ct);
        Assert.Contains("Rolled", current);
        Assert.Contains("rolls 1", current);
        var sequence = player.LastOutboundSequence;
        var frameCount = player.Frames.Count();
        await SendAsync(player, firstCommand, ct, sequence);
        await player.FenceAsync(ct);
        Assert.DoesNotContain(player.Frames.Skip(frameCount), IsDiceLine);
        Assert.Contains("Turn expired", await ChatAsync(player, firstCommand, ct));
        Assert.Contains("Board closed", await ChatAsync(player, "!dice leave", ct));
        current = await ChatAsync(player, "!dice", ct);
        Assert.DoesNotContain("+ bonus", current);
        Assert.Contains("rolls 1", current);

        var fatigue = server.Services.GetRequiredService<ICharacterFatigueDomainService>();
        var character = new CharacterId(player.WireUserId);
        await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services,
            () => fatigue.SpendAsync(character, 90, ct)));
        current = await ChatAsync(player, "!dice", ct);
        Assert.Contains("rolls 7", current);
        var paidLaps = 0;
        for (var attempt = 0; attempt < 16; attempt++)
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
        Assert.Contains("spot 0/11 | laps 0 | rolls 2", await ChatAsync(observer, "!dice", ct));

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
