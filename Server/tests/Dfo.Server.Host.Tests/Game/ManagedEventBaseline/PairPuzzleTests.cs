using System.Buffers.Binary;
using System.Text.Json;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Mail;
using Dfo.Server.Data.Networking;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.PairPuzzle;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

[Trait("Category", "Unit")]
public sealed class PairPuzzleTests
{
    private const int Activity = 2200;

    [Fact]
    public async Task Opens_from_managed_event_and_plays_from_clear_through_exactly_one_mail_reward()
    {
        await using var host = await ManagedEventBaselineHost.StartAsync(configureServices: services =>
        {
            ManagedEventBaselineHost.RegisterIsolatedSelection(services);
            services.AddSingleton<IPairPuzzleDefinitionSource, PuzzleContent>();
        });
        await host.SeedPlayerAsync();
        await host.SelectCharacterAsync();
        Assert.DoesNotContain(host.SelectedFrames, frame => Opcode(frame) == 0x0420);
        Assert.DoesNotContain(Assert.Single(host.SelectedMessages.OfType<EventInformationMessage>()).Information,
            row => row.EventId == Activity);
        await host.ConnectPlayerAsync();

        await Change(new(Activity, 0, "configure", "Pair puzzle", "Puzzle", "", "", "", host.Now, host.Now.AddDays(5)));
        await Change(new(Activity, 1, "enable"));
        Assert.Contains(Assert.Single(host.SelectedMessages.OfType<EventInformationMessage>()).Information,
            row => row.EventId == Activity);
        AssertState(State(host.SelectedFrames), board: 1, chances: 0, points: 0);
        await host.ReselectPairPuzzleAsync();
        Assert.Contains(Assert.Single(host.SelectedMessages.OfType<EventInformationMessage>()).Information,
            row => row.EventId == Activity);
        AssertState(State(host.SelectedFrames), board: 1, chances: 0, points: 0);
        await host.ConnectPlayerAsync();
        await Request(Choice(0, 0, 0, 1), 0x0436, [0, 19], chances: 0, points: 0);

        // One actual ordinary run goes through SET_PLAY_RESULT and its managed event refresh.
        await host.SettleClearAsync();
        AssertState(State(host.SelectedFrames), board: 1, chances: 1, points: 0);
        var run = Guid.NewGuid();
        Assert.False(await host.CreditPairPuzzleAsync(run, dungeon: 999));
        Assert.False(await host.CreditPairPuzzleAsync(run, level: 16));
        Assert.True(await host.CreditPairPuzzleAsync(run));
        Assert.False(await host.CreditPairPuzzleAsync(run));
        Assert.True(await host.CreditPairPuzzleAsync(Guid.NewGuid()));
        Assert.True(await host.CreditPairPuzzleAsync(Guid.NewGuid()));
        await host.ConnectPlayerAsync();

        await Request(Choice(0, 0, 4, 0), 0x0436, [0, 19], chances: 4, points: 0);
        await Request(Choice(0, 0, 0, 2), 0x0436, [1, 1, 0, 0, 0], chances: 3, points: 0);
        var replay = await host.DispatchPairPuzzleAsync(0x0436, Choice(0, 0, 0, 2), fresh: false);
        Assert.Empty(replay);
        await Request(Choice(0, 0, 0, 1), 0x0436, [1, 0, 0, 0, 0], chances: 2, points: 10, matched: [1]);
        await Request(Choice(0, 0, 0, 1), 0x0436, [0, 19], chances: 2, points: 10, matched: [1]);
        await Request(Choice(0, 2, 0, 3), 0x0436, [1, 0, 0, 0, 0], chances: 1, points: 20, matched: [1, 2]);
        await Request(Choice(1, 0, 1, 1), 0x0436, [1, 0, 0, 0, 0], chances: 0, points: 30, matched: [1, 2, 3]);

        await host.ConnectPlayerAsync();
        await Request(Redeem(150), 0x0437, [0, 19], chances: 0, points: 30, matched: [1, 2, 3]);
        await Request(Redeem(30), 0x0437, [1, 0, 0, 0, 0], chances: 0, points: 0, matched: [1, 2, 3]);
        await Request(Redeem(30), 0x0437, [0, 19], chances: 0, points: 0, matched: [1, 2, 3]);
        var mail = Assert.Single(await host.PairPuzzleMailAsync());
        Assert.Equal(3, Assert.IsType<MailAsset.Stackable>(Assert.Single(mail.Attachments).Asset).ItemId);
        Assert.True(await host.CreditPairPuzzleAsync(Guid.NewGuid()));
        await Request(Choice(1, 2, 1, 3), 0x0436, [1, 0, 0, 0, 0], chances: 0, points: 10, matched: [1, 2, 3, 4]);

        host.Now = host.Now.AddDays(1);
        Assert.True(await host.CreditPairPuzzleAsync(Guid.NewGuid()));
        var nextDay = await host.DispatchPairPuzzleAsync(0x0437, Redeem(30));
        AssertState(State(nextDay), board: 2, chances: 1, points: 10);
        await host.RenewPairPuzzleGmAsync();
        await Change(new(Activity, 2, "disable"));
        Assert.DoesNotContain(host.SelectedFrames, frame => Opcode(frame) == 0x0420);
        Assert.False(await host.CreditPairPuzzleAsync(Guid.NewGuid()));
        var closed = await host.DispatchPairPuzzleAsync(0x0436, Choice(0, 0, 0, 1));
        Assert.Equal(new byte[] { 0, 19 }, Assert.Single(closed)[15..]);

        async Task Change(EventChange change)
        {
            using var response = await host.ChangeAsGmAsync(change);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            Assert.Equal(1, await host.DrainConfigurationRefreshAsync());
        }

        async Task Request(byte[] body, ushort opcode, byte[] expected, ushort chances, ushort points, byte[]? matched = null)
        {
            var frames = await host.DispatchPairPuzzleAsync(opcode, body);
            Assert.Equal(expected, Assert.Single(frames, frame => frame[0] == 1 && Opcode(frame) == opcode)[15..]);
            AssertState(State(frames), board: 1, chances, points, matched);
        }
    }

    [Fact]
    public async Task Full_board_rolls_over_online_at_six_and_points_can_buy_the_150_point_reward()
    {
        await using var host = await ManagedEventBaselineHost.StartAsync(configureServices: services =>
        {
            ManagedEventBaselineHost.RegisterIsolatedSelection(services);
            services.AddSingleton<IPairPuzzleDefinitionSource, PuzzleContent>();
        }, overrides: new Dictionary<string, string?> { ["Game:DailyResetTime"] = "06:00:00" });
        await host.SeedPlayerAsync();
        await host.ConnectPlayerAsync();
        using (var configure = await host.ChangeAsGmAsync(new(Activity, 0, "configure", "Pair puzzle", "Puzzle", "", "", "",
            host.Now, host.Now.AddDays(2))))
            Assert.True(configure.IsSuccessStatusCode, await configure.Content.ReadAsStringAsync());
        using (var enable = await host.ChangeAsGmAsync(new(Activity, 1, "enable")))
            Assert.True(enable.IsSuccessStatusCode, await enable.Content.ReadAsStringAsync());

        for (var run = 0; run < 21; run++)
            Assert.True(await host.CreditPairPuzzleAsync(Guid.NewGuid()));

        for (var pair = 0; pair < 8; pair++)
            await Match(pair, board: 1, chances: (ushort)(20 - pair), points: (ushort)((pair + 1) * 10),
                matched: [.. Enumerable.Range(1, pair + 1).Select(i => (byte)i)]);

        var full = await host.DispatchPairPuzzleAsync(0x0436, Choice(3, 2, 3, 3));
        Assert.Equal(new byte[] { 0, 19 }, Assert.Single(full, frame => frame[0] == 1)[15..]);
        AssertState(State(full), board: 1, chances: 13, points: 80, matched: [1, 2, 3, 4, 5, 6, 7, 8]);

        var gameTime = host.Now.ToOffset(IDailyResetRuleService.BusinessOffset);
        var nextReset = new DateTimeOffset(gameTime.AddDays(1).Date.AddHours(6), gameTime.Offset);
        host.Now = nextReset.AddTicks(-1);
        AssertState(State(await host.DispatchPairPuzzleAsync(0x0437, Redeem(150))), board: 1, chances: 13,
            points: 80, matched: [1, 2, 3, 4, 5, 6, 7, 8]);
        host.Now = host.Now.AddTicks(1);
        var reset = State(await host.RefreshPairPuzzleAsync());
        Assert.Equal(1, reset[0]);
        AssertState(reset, board: 2, chances: 0, points: 80);

        for (var pair = 0; pair < 7; pair++)
        {
            Assert.True(await host.CreditPairPuzzleAsync(Guid.NewGuid()));
            await Match(pair, board: 2, chances: 0, points: (ushort)(90 + pair * 10),
                matched: [.. Enumerable.Range(8 - pair, pair + 1).Select(i => (byte)i)]);
        }

        var redeemed = await host.DispatchPairPuzzleAsync(0x0437, Redeem(150));
        Assert.Equal(new byte[] { 1, 0, 0, 0, 0 }, Assert.Single(redeemed, frame => frame[0] == 1)[15..]);
        AssertState(State(redeemed), board: 2, chances: 0, points: 0, matched: [2, 3, 4, 5, 6, 7, 8]);
        var duplicate = await host.DispatchPairPuzzleAsync(0x0437, Redeem(150));
        Assert.Equal(new byte[] { 0, 19 }, Assert.Single(duplicate, frame => frame[0] == 1)[15..]);
        var mail = Assert.Single(await host.PairPuzzleMailAsync());
        Assert.Equal(3033, Assert.IsType<MailAsset.Stackable>(Assert.Single(mail.Attachments).Asset).ItemId);

        async Task Match(int pair, byte board, ushort chances, ushort points, byte[] matched)
        {
            var row = (byte)(pair / 2);
            var column = (byte)(pair % 2 * 2);
            var frames = await host.DispatchPairPuzzleAsync(0x0436, Choice(row, column, row, (byte)(column + 1)));
            Assert.Equal(new byte[] { 1, 0, 0, 0, 0 }, Assert.Single(frames, frame => frame[0] == 1)[15..]);
            AssertState(State(frames), board, chances, points, matched);
        }
    }

    [Fact]
    public async Task Successful_selection_grants_five_once_per_account_and_game_day()
    {
        await using var host = await ManagedEventBaselineHost.StartAsync(configureServices: services =>
        {
            ManagedEventBaselineHost.RegisterIsolatedSelection(services);
            services.AddSessionEntryParticipant<PairPuzzleLoginParticipant>();
            services.AddSingleton<IPairPuzzleDefinitionSource, PuzzleContent>();
        });
        await host.SeedPlayerAsync();
        await host.PreparePairPuzzleAlternateAsync();
        using (var setup = await host.ChangeAsGmAsync(new(Activity, 0, "configure", "Pair puzzle", "Puzzle", "", "", "",
            host.Now, host.Now.AddDays(3))))
            Assert.True(setup.IsSuccessStatusCode, await setup.Content.ReadAsStringAsync());
        using (var enable = await host.ChangeAsGmAsync(new(Activity, 1, "enable")))
            Assert.True(enable.IsSuccessStatusCode, await enable.Content.ReadAsStringAsync());

        await host.SelectCharacterAsync();
        AssertState(State(host.SelectedFrames), board: 1, chances: 5, points: 0);
        await host.ConnectPlayerAsync();
        var match = await host.DispatchPairPuzzleAsync(0x0436, Choice(0, 0, 0, 1));
        AssertState(State(match), board: 1, chances: 4, points: 10, matched: [1]);
        await host.ReselectPairPuzzleAsync(rosterIndex: 1, characterId: 47);
        AssertState(State(host.SelectedFrames), board: 1, chances: 4, points: 10, matched: [1]);

        host.Now = host.Now.AddDays(1);
        await host.ReselectPairPuzzleAsync();
        AssertState(State(host.SelectedFrames), board: 2, chances: 5, points: 10);
        await host.ReselectPairPuzzleAsync();
        AssertState(State(host.SelectedFrames), board: 2, chances: 5, points: 10);

        host.Now = host.Now.AddDays(1);
        await host.ReselectPairPuzzleAsync();
        AssertState(State(host.SelectedFrames), board: 1, chances: 5, points: 10);
    }

    [PvfFact]
    public async Task Actual_archive_can_activate_and_has_both_mail_reward_boxes()
    {
        var path = new PvfContentOptions().ResolveArchivePath()!;
        var now = DateTimeOffset.UtcNow;
        await using var host = await GmTestHost.StartAsync(realContent: true,
            configuration: new Dictionary<string, string?> { ["Pvf:ArchivePath"] = path });
        var csrf = await host.SignInAsync();
        using var configure = await host.PostAsync("/api/gm/v1/events", csrf,
            new EventChange(Activity, 0, "configure", "Pair puzzle", "Puzzle", "", "", "", now.AddDays(-1), now.AddDays(1)));
        Assert.True(configure.IsSuccessStatusCode, await configure.Content.ReadAsStringAsync());
        using var enable = await host.PostAsync("/api/gm/v1/events", csrf, new EventChange(Activity, 1, "enable"));
        Assert.True(enable.IsSuccessStatusCode, await enable.Content.ReadAsStringAsync());
        var decoded = await host.Services.GetRequiredService<IPairPuzzleDefinitionSource>().ReadAsync(default);
        Assert.Equal(14, decoded.Boards.Length);
        var configuration = await host.Services.GetRequiredService<IEventPersistence>().ConfigurationAsync(Activity, default);
        var definition = configuration?.State?.Deserialize<PairPuzzleDefinition>();
        Assert.NotNull(definition);
        // The bundled A21 card.img has nine zero-based frames; zero is not a playable face.
        var board = Assert.Single(definition.Boards);
        Assert.Equal(1, board.Id);
        Assert.All(board.Cards, face => Assert.InRange(face, 1, 8));
        Assert.Equal(new PairPuzzleReward[] { new(30, 490000684), new(150, 490000685) }, definition.Rewards);
    }

    private static ushort Opcode(byte[] frame) => BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1));

    private static byte[] State(IReadOnlyList<byte[]> frames) =>
        Assert.Single(frames, frame => frame[0] == 0 && Opcode(frame) == 0x0420)[15..];

    private static void AssertState(byte[] body, byte board, ushort chances, ushort points, byte[]? matched = null)
    {
        Assert.Equal(14, body.Length);
        Assert.Equal(board, body[1]);
        Assert.Equal(matched ?? [], body[2..10].Where(card => card != 0));
        Assert.Equal(chances, BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(10)));
        Assert.Equal(points, BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(12)));
    }

    private static byte[] Choice(byte row1, byte column1, byte row2, byte column2) =>
        [.. new byte[14], row1, column1, row2, column2];

    private static byte[] Redeem(ushort points)
    {
        var body = new byte[16];
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(14), points);
        return body;
    }

    private sealed class PuzzleContent : IPairPuzzleDefinitionSource
    {
        public ValueTask<PairPuzzleDefinition> ReadAsync(CancellationToken ct) => ValueTask.FromResult(new PairPuzzleDefinition(
            17, 86, 0,
            [new(1, [1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8]),
             new(2, [8, 8, 7, 7, 6, 6, 5, 5, 4, 4, 3, 3, 2, 2, 1, 1]),
             new(3, [9, 9, 10, 10, 11, 11, 12, 12, 13, 13, 14, 14, 15, 15, 16, 16])],
            [new(30, 3), new(150, 3033)]));
    }
}

internal sealed partial class ManagedEventBaselineHost
{
    internal async Task<IReadOnlyList<byte[]>> DispatchPairPuzzleAsync(ushort opcode, byte[] body, bool fresh = true)
    {
        outbound.Clear();
        var registration = Get<IEnumerable<GameMessageDecoderRegistration>>().Single(row => row.Selector == 1 && row.Type == opcode);
        var decoder = (IGameMessageDecoder)Services.GetRequiredService(registration.DecoderType);
        var metadata = new GameMessageMetadata(1, opcode, 0, 1)
        {
            InboundOrdinal = 1,
            SequenceIsFresh = fresh,
        };
        var request = decoder.Decode(metadata, body);
        Assert.NotNull(request);
        await Get<INetworkMessageDispatcher>().DispatchAsync(new(Connection), request, default);
        return SelectedFrames;
    }

    internal Task<bool> CreditPairPuzzleAsync(Guid run, int dungeon = 1, int level = 86) =>
        WriteAsync(() => Get<IPairPuzzleDomainService>().RecordClearAsync(Session.AccountId, run, dungeon, level, Now, default));

    internal ValueTask<IReadOnlyList<MailView>> PairPuzzleMailAsync() =>
        TestUseCase.Mailbox(Services).InboxAsync(Session.CharacterId);

    internal async Task<IReadOnlyList<byte[]>> RefreshPairPuzzleAsync()
    {
        const string task = "pair-puzzle.daily-refresh";
        outbound.Clear();
        await Get<ICommandBus>().SendInternalAsync(new ScheduledGameplayTaskCommand(task, new() { Requested = Now }, 1),
            new(GameplayCallSource.Timer, GameplayCallChain.NewRoot(GameplayCallSource.Timer),
                $"timer:ScheduledTaskHostedService/{task}", InternalCommandCancellation.BodyOnly), default);
        return SelectedFrames;
    }

    internal async Task RenewPairPuzzleGmAsync() => csrf = await host.SignInAsync();

    internal Task PreparePairPuzzleAlternateAsync() => host.ExecuteAsync("""
        UPDATE characters SET name_bytes=X'416C74', level=86, highest_level=86,
            exp=(SELECT exp FROM characters WHERE character_id=1) WHERE character_id=47;
        """);

    internal async Task ReselectPairPuzzleAsync(ushort rosterIndex = 0, int characterId = 1)
    {
        GmTestPlayers.Cleanup(host, Session);
        await SelectRosterCharacterAsync(rosterIndex, characterId);
    }
}
