using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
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
    public async Task Native_board_rolls_a_full_lap_and_pays_once_with_persistent_account_progress()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        var clock = new DiceClock { Now = new(2026, 8, 13, 21, 59, 0, TimeSpan.Zero) };
        await using var server = await CharacterizationHost.StartAsync(new() { Clock = clock }, ct);
        using var player = await server.EnterWorldAsync("dice-player", "dice", "DicePlayer", ct);
        using var observer = await server.EnterWorldAsync("dice-observer", "dice-other", "DiceOther", ct);
        await player.MoveToSharedAreaAsync(ct);
        await observer.MoveToSharedAreaAsync(ct);
        Assert.Equal(Failure, await InfoAsync(player, ct));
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

        Assert.Equal(new byte[] { 1, 0, 0, 2, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, await InfoAsync(player, ct));

        var first = await RollAsync(player, ct);
        Assert.Equal(1, first[0]);
        var landedOnRollAgain = (first[1] + first[2]) % 28 == 7;
        var remaining = landedOnRollAgain ? 2 : 1;
        Assert.Equal(remaining, BinaryPrimitives.ReadUInt16LittleEndian(first.AsSpan(3)));
        var line = await DiceLineAsync(player, ct);
        Assert.Contains("Rolled", line);
        Assert.Equal(landedOnRollAgain, line.Contains("Extra roll +1", StringComparison.Ordinal));
        await player.SendAsync(0x0282, [], ct);
        var current = await InfoAsync(player, ct);
        Assert.Equal(remaining, BinaryPrimitives.ReadUInt16LittleEndian(current.AsSpan(5)));

        var fatigue = server.Services.GetRequiredService<ICharacterFatigueDomainService>();
        var character = new CharacterId(player.WireUserId);
        await TestGameplay.RunAsync(server.Services, () => TestUseCase.RunAsync(server.Services,
            () => fatigue.SpendAsync(character, 90, ct)));
        Assert.Equal(remaining + 6, BinaryPrimitives.ReadUInt16LittleEndian((await InfoAsync(player, ct)).AsSpan(5)));
        var paidLaps = 0;
        var exhausted = false;
        for (var attempt = 0; attempt < 64 && !exhausted; attempt++)
        {
            var roll = await RollAsync(player, ct);
            if (roll.SequenceEqual(Failure))
            {
                exhausted = true;
                break;
            }
            line = await DiceLineAsync(player, ct);
            Assert.Contains("Rolled", line);
            var laps = (int)BinaryPrimitives.ReadUInt32LittleEndian(roll.AsSpan(5));
            Assert.Equal(laps > paidLaps, line.Contains("Lap completed", StringComparison.Ordinal));
            if (laps == paidLaps) continue;
            paidLaps = laps;
            Assert.Contains("Mailed 310 gold", line);
        }
        Assert.True(exhausted);
        Assert.True(paidLaps >= 1);
        var totals = Assert.Single(await server.QueryAsync("""
            SELECT COUNT(*), SUM(a.gold_amount), MAX(m.receiver_character_id)
            FROM mailbox_messages m JOIN mailbox_attachments a USING(message_id)
            WHERE m.delivery_key LIKE 'dice-board:%';
            """, ct));
        Assert.Equal(new object[] { (long)paidLaps, (long)paidLaps * 310, (long)character.Value }, totals);
        current = await InfoAsync(player, ct);
        Assert.Equal(paidLaps, BinaryPrimitives.ReadUInt16LittleEndian(current.AsSpan(1)));
        Assert.Equal(0, BinaryPrimitives.ReadUInt16LittleEndian(current.AsSpan(5)));
        var position = BinaryPrimitives.ReadUInt16LittleEndian(current.AsSpan(7));

        await player.SendAsync(0x0011, [3, 0, 0, 0, 0, 0, 0, .. WireClient.DStrings("ordinary area chat")], ct);
        await observer.ReadUntilAsync(f => f.Is(0, 0x000C) && f.Body.Length >= 8 && f.Body[8..].SequenceEqual("ordinary area chat"u8), ct);
        Assert.DoesNotContain(observer.Frames, IsDiceLine);
        Assert.Equal(new byte[] { 1, 0, 0, 2, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, await InfoAsync(observer, ct));

        var (mId, ticket) = await server.IssueTicketAsync("dice", ct);
        using var second = await server.ConnectAsync("dice-same-account", ct);
        await second.LoginAsync(mId, ticket, ct);
        await second.CreateCharacterAsync("DiceSecond", ct);
        await second.SelectCharacterAsync(ct, rosterIndex: 1);
        await second.MoveToSharedAreaAsync(ct);
        Assert.NotEqual(player.WireUserId, second.WireUserId);
        var shared = await InfoAsync(second, ct);
        Assert.Equal(paidLaps, BinaryPrimitives.ReadUInt16LittleEndian(shared.AsSpan(1)));
        Assert.Equal(0, BinaryPrimitives.ReadUInt16LittleEndian(shared.AsSpan(5)));
        Assert.Equal(position, BinaryPrimitives.ReadUInt16LittleEndian(shared.AsSpan(7)));

        clock.Now = clock.Now.AddMinutes(1);
        var reset = await InfoAsync(second, ct);
        Assert.Equal(paidLaps, BinaryPrimitives.ReadUInt16LittleEndian(reset.AsSpan(1)));
        Assert.Equal(2, BinaryPrimitives.ReadUInt16LittleEndian(reset.AsSpan(5)));
        Assert.Equal(position, BinaryPrimitives.ReadUInt16LittleEndian(reset.AsSpan(7)));

        var sessions = server.Services.GetRequiredService<ISelectedSessionDomainService>();
        var online = server.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>();
        await TestGameplay.RunAsync(server.Services, () =>
        {
            var selected = Assert.IsType<Dfo.Server.Data.World.SelectedSessionIdentity>(sessions.FindByWireUserId(second.WireUserId));
            Assert.NotNull(online.LeaveTown(selected, TownAreaDepartureReason.DungeonSelection));
            return Task.CompletedTask;
        });
        Assert.Equal(Failure, await RollAsync(second, ct));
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
        // Identity-only EVENT_INFO row: id 145, reserved/dstring lengths and detail flag all zero.
        Assert.True(calendar.Body.IndexOf(new byte[] { 0x91, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }) >= 0);

        Assert.Equal(new byte[] { 1, 0, 0, 2, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, await InfoAsync(player, ct));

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
        Assert.Equal(remaining, BinaryPrimitives.ReadUInt16LittleEndian(reopened.Body[5..]));
        var mail = Assert.Single(await server.QueryAsync("""
            SELECT a.gold_amount, m.receiver_character_id FROM mailbox_messages m
            JOIN mailbox_attachments a USING(message_id) WHERE m.delivery_key LIKE 'dice-board:%';
            """, ct));
        Assert.Equal(new object[] { 310L, (long)player.WireUserId }, mail);
    }

    private static readonly byte[] Failure = [0, 9];

    private static async Task<byte[]> InfoAsync(WireClient client, CancellationToken ct)
    {
        await client.SendAsync(0x0276, [], ct);
        return (await client.ReadUntilAsync(frame => frame.Is(1, 0x0276), ct)).Body.ToArray();
    }

    private static async Task<byte[]> RollAsync(WireClient client, CancellationToken ct)
    {
        await client.SendAsync(0x0277, [2], ct);
        return (await client.ReadUntilAsync(frame => frame.Is(1, 0x0277), ct)).Body.ToArray();
    }

    private static async Task<string> DiceLineAsync(WireClient client, CancellationToken ct) =>
        Encoding.UTF8.GetString((await client.ReadUntilAsync(IsDiceLine, ct)).Body[5..]);

    // The roll summary is a chat-line notice sent only to the roller.
    private static bool IsDiceLine(WireFrame frame) =>
        frame.Is(0, 0x01F7) && frame.Body.Length > 5 && frame.Body[5..].StartsWith("[Dice]"u8);

    private sealed class DiceClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; }
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
