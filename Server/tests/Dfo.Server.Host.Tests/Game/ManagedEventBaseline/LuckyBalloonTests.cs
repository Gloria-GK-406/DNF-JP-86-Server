using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Mail;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Mail;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.DungeonClear;
using Dfo.Server.Protocol.Game.LuckyBalloon;
using Dfo.Server.Protocol.Game.Mailbox;
using Dfo.Server.Protocol.Game.SendChat;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

[Trait("Category", "Unit")]
public sealed class LuckyBalloonTests
{
    private const int EventId = 2356;
    private const int GameHeaderLength = 15;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Gm_switch_projects_the_balloon_npc_and_does_not_duplicate_a_static_variant(bool staticNpc)
    {
        var seria = new TownDefinition(2, "Underfoot", [new(0, "town/underfoot/gate.map", TownAreaKind.Gate, 474, 234)]);
        await using var server = await ManagedEventBaselineHost.StartAsync(
            configureServices: services =>
            {
                ManagedEventBaselineHost.RegisterBalloonFixtures(services);
                services.AddSingleton(TestRequired.Absent<ITownDefinitionSource>((method, arguments) => method.Name switch
                {
                    nameof(ITownDefinitionSource.GetAsync) => ValueTask.FromResult<TownDefinition?>(
                        Equals(arguments![0], seria.TownId) ? seria : null),
                    nameof(ITownDefinitionSource.GetNpcIdsAsync) => ValueTask.FromResult<IReadOnlyList<int>>(
                        staticNpc && Equals(arguments![0], "town/underfoot/(f)gate.map") ? [20175, 20176] : []),
                    _ => throw new NotSupportedException(method.Name),
                }));
            },
            overrides: new Dictionary<string, string?> { ["LuckyBalloon:EnableTownNpc"] = "true" });
        await server.SeedPlayerAsync();
        await server.SelectCharacterAsync();
        Assert.Empty(NpcFrames("20175"));
        Assert.Empty(NpcFrames("20176"));
        server.StandInDarkCitySeriaRoom();

        await ChangeAsync(Edit(server), [2]);
        await ChangeAsync(new(EventId, 1, "enable"), [2, 1]);
        await ChangeAsync(new(EventId, 2, "disable"), [2]);
        await ChangeAsync(new(EventId, 3, "enable"), [2, 1]);

        IEnumerable<byte[]> NpcFrames(string npcId) => server.SelectedFrames.Where(frame => Is(frame, 0, 0x027F))
            .Select(frame => frame[GameHeaderLength..])
            .Where(body => Encoding.ASCII.GetString(body.AsSpan(5)).Contains($"[npc]{npcId} ", StringComparison.Ordinal));

        async Task ChangeAsync(EventChange change, byte[] expected)
        {
            using var response = await server.ChangeAsGmAsync(change);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            Assert.Equal(1, await server.DrainConfigurationRefreshAsync());
            AssertPlacement("20175", "`left` 710 300 0", expected);
            AssertPlacement("20176", "`right` 365 290 0", expected);
        }

        void AssertPlacement(string npcId, string position, byte[] expected)
        {
            var frames = NpcFrames(npcId).ToArray();
            Assert.Equal(staticNpc ? [] : expected, frames.Select(body => body[0]));
            Assert.All(frames, body => Assert.Equal($"[map]2 0[/map][npc]{npcId} {position}[/npc]",
                Encoding.ASCII.GetString(body.AsSpan(5))));
        }
    }

    [Fact]
    public async Task Enabled_balloon_event_publishes_a_native_board_at_world_entry()
    {
        await using var server = await StartAsync();
        var entry = Assert.Single((await server.ListAsGmAsync()).Entries, value => value.EventId == EventId);
        Assert.False(entry.Enabled);
        using var invalid = await server.ChangeAsGmAsync(Edit(server) with
        { Parameters = JsonSerializer.SerializeToElement(new { dailyBoxLimit = 0 }) });
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, invalid.StatusCode);
        await EnableAndSelectAsync(server);
        var tail = Body(server.SelectedFrames, 0, 0x006C)[^51..];
        Assert.Equal(1, tail[0]);
        Assert.Equal(EventId, BinaryPrimitives.ReadUInt16LittleEndian(tail.AsSpan(1)));
        Assert.Equal(new uint[] { 490002058, 490002059, 490002060, 490002061, 3, 1, 1, 0, 0, 0, 0, 0 },
            Enumerable.Range(0, 12).Select(i => BinaryPrimitives.ReadUInt32LittleEndian(tail.AsSpan(3 + 4 * i))));
        var board = Board(server.SelectedFrames);
        Assert.Equal(0, board.Popped);
        Assert.Equal(new[] { 0, 0, 0, 0 }, board.Darts);
        Assert.Equal(new[] { 16, 16, 16, 16 }, Enumerable.Range(0, 4)
            .Select(color => board.Cells.Count(cell => cell % 10 == color)));
        Assert.Single(board.Cells, cell => cell >= 100);
    }

    [Fact]
    public async Task A_clear_counts_toward_reset_and_darts_pay_anniversary_coins_through_the_mailbox()
    {
        await using var server = await StartAsync();
        await EnableAndSelectAsync(server);
        var entry = Board(server.SelectedFrames);
        await server.DispatchBalloonFrameAsync(0x04D9, NativeAction(0), 10);
        Assert.Equal(new byte[] { 0, 0 }, Body(server.SelectedFrames, 1, 0x04D9));
        Assert.Contains("飞镖已用尽", Encoding.UTF8.GetString(Body(server.SelectedFrames, 0, 0x01F7)));

        await server.SubmitBalloonClearAsync();
        await server.DispatchBalloonFrameAsync(0x04D9, NativeAction(0), 11);
        Assert.Contains("回到城镇", Encoding.UTF8.GetString(Body(server.SelectedFrames, 0, 0x01F7)));
        await server.ReturnFromBalloonClearAsync();
        Assert.Equal(0, Board(server.SelectedFrames).Darts.Sum());
        await server.SeedBalloonDartsAsync();
        await server.DispatchBalloonFrameAsync(0x0011, Chat("!balloon ui"), 12);
        Assert.Equal(new byte[] { 0, 0, 0, 0, 16, 0, 0, 0 }, Body(server.SelectedFrames, 0, 0x04B0));
        var earned = Board(server.SelectedFrames);
        Assert.Equal(new[] { 16, 16, 16, 16 }, earned.Darts);
        Assert.Equal(entry.Cells, earned.Cells);
        Assert.Equal(1, earned.WeeklyClears);

        await server.DispatchBalloonFrameAsync(0x04D9, NativeAction(9), 13);
        Assert.Equal(new byte[] { 0, 0 }, Body(server.SelectedFrames, 1, 0x04D9));
        Assert.Equal(0, Board(server.SelectedFrames).Popped);
        await server.DispatchBalloonFrameAsync(0x04D9, NativeAction(0), 14);
        Assert.Equal(new byte[] { 1, 0, 0, 0, 0, 0 }, Body(server.SelectedFrames, 1, 0x04D9));
        var first = Board(server.SelectedFrames);
        Assert.Equal(15, first.Darts[0]);
        Assert.InRange(first.Popped, 1, 17);
        await server.DispatchBalloonFrameAsync(0x04D9, NativeAction(0), 14, fresh: false);
        Assert.Equal(new byte[] { 0, 0 }, Body(server.SelectedFrames, 1, 0x04D9));
        await server.DispatchBalloonFrameAsync(0x0011, Chat("!balloon"), 15);
        Assert.Equal(first.Cells, Board(server.SelectedFrames).Cells);
        Assert.Equal(first.Darts, Board(server.SelectedFrames).Darts);

        await server.ReconnectBalloonPlayerAsync();
        Assert.Equal(first.Cells, Board(server.SelectedFrames).Cells);
        ushort sequence = 20;
        for (var color = 0; color < 4; color++)
            while (Board(server.SelectedFrames).Cells.Any(cell => cell % 10 == color && cell / 10 % 10 == 0))
            {
                var wire = color == 0 ? (ushort)0x0011 : (ushort)0x04D9;
                await server.DispatchBalloonFrameAsync(wire,
                    color == 0 ? Chat("!balloon 1") : NativeAction(color), sequence++);
                Assert.InRange(sequence, (ushort)20, (ushort)84);
                Assert.NotEmpty(Body(server.SelectedFrames, 0, 0x01F7));
            }
        Assert.Equal(64, Board(server.SelectedFrames).Popped);
        var reward = await server.ReadInboxAsync();
        Assert.Equal(8, reward.SelectMany(mail => mail.Attachments).Sum(attachment =>
        {
            var stack = Assert.IsType<MailAsset.Stackable>(attachment.Asset);
            Assert.Equal(490002056, stack.ItemId);
            return stack.Count;
        }));
        await server.DispatchBalloonFrameAsync(0x04D9, NativeAction(3), sequence++);
        Assert.Equal(new byte[] { 0, 0 }, Body(server.SelectedFrames, 1, 0x04D9));
        Assert.Equal(reward.Count, (await server.ReadInboxAsync()).Count);
        foreach (var attachment in reward.SelectMany(mail => mail.Attachments))
            await server.ClaimMailboxAttachmentAsync(attachment.Id, sequence++);
        Assert.All((await server.ReadInboxAsync()).SelectMany(mail => mail.Attachments),
            attachment => Assert.True(attachment.Claimed));

        await server.DispatchBalloonFrameAsync(0x04D9, NativeAction(0, reset: true), sequence++);
        var next = Board(server.SelectedFrames);
        Assert.Equal(1, next.Resets);
        Assert.Equal(0, next.Popped);
        await server.DispatchBalloonFrameAsync(0x04D9, NativeAction(0, reset: true), sequence++);
        Assert.Equal(new byte[] { 0, 0 }, Body(server.SelectedFrames, 1, 0x04D9));
        Assert.Equal(next.Cells, Board(server.SelectedFrames).Cells);

        server.Now = server.Now.AddDays(1);
        await server.DispatchBalloonFrameAsync(0x0011, Chat("!balloon"), sequence++);
        var nextDay = Board(server.SelectedFrames);
        Assert.Equal(new[] { 0, 0, 0, 0 }, nextDay.Darts);
        Assert.Equal(next.Cells, nextDay.Cells);
        Assert.Equal(1, nextDay.Resets);
        server.Now = server.Now.AddDays(2);
        await server.DispatchBalloonFrameAsync(0x0011, Chat("!balloon"), sequence++);
        var nextWeek = Board(server.SelectedFrames);
        Assert.Equal(0, nextWeek.Resets);
        Assert.Equal(0, nextWeek.WeeklyClears);

        await server.SignInBalloonGmAgainAsync();
        using var disabled = await server.ChangeAsGmAsync(new(EventId, 2, "disable"));
        Assert.True(disabled.IsSuccessStatusCode, await disabled.Content.ReadAsStringAsync());
        await server.DispatchBalloonFrameAsync(0x04D9, NativeAction(3), sequence);
        Assert.Equal(new byte[] { 0, 0 }, Body(server.SelectedFrames, 1, 0x04D9));
        Assert.DoesNotContain(server.SelectedFrames, frame => Is(frame, 0, 0x049D));
    }

    [Fact]
    public async Task Drop_roll_checks_the_monster_rank_and_recommended_ordinary_dungeon()
    {
        await using var server = await StartAsync();
        await EnableAndSelectAsync(server);
        await server.VerifyBalloonDropRollsAsync();
    }

    private static Task<ManagedEventBaselineHost> StartAsync() =>
        ManagedEventBaselineHost.StartAsync(configureServices: ManagedEventBaselineHost.RegisterBalloonFixtures);

    private static EventChange Edit(ManagedEventBaselineHost server) => new(EventId, 0, "configure",
        "幸运气球", "气球", "", "", "", server.Now.AddHours(-1), server.Now.AddDays(7),
        JsonSerializer.SerializeToElement(new { monsterBoxPercent = 0, dailyBoxLimit = 1, clearsPerReset = 1 }));

    private static async Task EnableAndSelectAsync(ManagedEventBaselineHost server)
    {
        using var configured = await server.ChangeAsGmAsync(Edit(server));
        Assert.True(configured.IsSuccessStatusCode, await configured.Content.ReadAsStringAsync());
        using var enabled = await server.ChangeAsGmAsync(new(EventId, 1, "enable"));
        Assert.True(enabled.IsSuccessStatusCode, await enabled.Content.ReadAsStringAsync());
        await server.SeedPlayerAsync();
        await server.SelectCharacterAsync();
    }

    private static bool Is(byte[] frame, byte selector, ushort type) =>
        frame[0] == selector && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == type;

    private static byte[] Body(IReadOnlyList<byte[]> frames, byte selector, ushort type) =>
        Assert.Single(frames, frame => Is(frame, selector, type))[GameHeaderLength..];

    private static BoardFrame Board(IReadOnlyList<byte[]> frames)
    {
        var body = Body(frames, 0, 0x049D);
        Assert.Equal(165, body.Length);
        Assert.Equal(EventId, BinaryPrimitives.ReadInt32LittleEndian(body));
        Assert.Equal(1, body[4]);
        return new(Enumerable.Range(0, 4).Select(i => BinaryPrimitives.ReadInt32LittleEndian(body.AsSpan(5 + 4 * i))).ToArray(),
            BinaryPrimitives.ReadInt32LittleEndian(body.AsSpan(21)), BinaryPrimitives.ReadInt32LittleEndian(body.AsSpan(25)), body[37..101]);
    }

    private sealed record BoardFrame(int[] Darts, int Resets, int WeeklyClears, byte[] Cells)
    {
        public int Popped => Cells.Count(cell => cell / 10 % 10 == 1);
    }

    private static byte[] NativeAction(int color, bool reset = false)
    {
        var body = Enumerable.Repeat((byte)0xA5, 22).ToArray();
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(14), reset ? 1 : 0);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(18), color);
        return body;
    }

    private static byte[] Chat(string text)
    {
        var encoded = Encoding.UTF8.GetBytes(text);
        var body = new byte[11 + encoded.Length];
        body[0] = 3;
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(7), encoded.Length);
        encoded.CopyTo(body, 11);
        return body;
    }
}

internal sealed partial class ManagedEventBaselineHost
{
    private long balloonOrdinal;

    internal static void RegisterBalloonFixtures(IServiceCollection services)
    {
        RegisterIsolatedSelection(services);
        services.AddSingleton(TestRequired.Absent<ITownDefinitionSource>((method, _) =>
            method.Name == nameof(ITownDefinitionSource.GetAsync)
                ? ValueTask.FromResult<TownDefinition?>(null) : throw new NotSupportedException(method.Name)));
        services.AddSingleton<ICharacterCurrentStateQueryDomainService, BalloonCharacterContent>();
    }

    private sealed class BalloonCharacterContent(TimeProvider clock, IChannelEntryDomainService channels,
        IEventPlayerProjectionDomainService events) : ICharacterCurrentStateQueryDomainService
    {
        public async ValueTask<SelectCharacterResult> ReadAsync(SelectedSessionIdentity session, CancellationToken ct)
        {
            var at = clock.GetUtcNow();
            var entry = CharacterContent.Entry(session.AccountId, session.CharacterId, at,
                await channels.ResolveAsync(session.ListenerPort, ct), new([]));
            return entry with { Events = await events.ReadAtAsync(session.AccountId, at, ct) };
        }
    }

    internal Task SubmitBalloonClearAsync() => SendClearResultAsync();

    internal Task SeedBalloonDartsAsync() => WriteAsync(async () =>
    {
        var store = Get<ILuckyBalloonPersistence>();
        var current = await store.ReadAsync(Session.AccountId, "initial", default);
        Assert.NotNull(current);
        await store.SaveAsync(Session.AccountId, "initial", current with { Darts = [16, 16, 16, 16] }, default);
        return true;
    });

    internal Task VerifyBalloonDropRollsAsync() => WriteAsync(async () =>
    {
        var context = new MonsterDropContext(new(Guid.NewGuid()), 1, 19, new(0, 0), 1, DungeonDifficulty.Normal,
            1, 85, 3, Session.CharacterId, [new(Session.AccountId, Session.CharacterId)], DropDrawMultipliers.Default)
            { AllowsActivityMonsterDrops = true };
        var balloons = Get<ILuckyBalloonDomainService>();
        var box = await balloons.DrawBoxAsync(context, default);
        Assert.Equal(490002057, box?.ItemId);
        Assert.Null(await balloons.DrawBoxAsync(context with { MonsterRank = 0 }, default));
        Assert.Null(await balloons.DrawBoxAsync(context with { AllowsActivityMonsterDrops = false }, default));
        Assert.Null(await balloons.DrawBoxAsync(context with { DungeonId = 999 }, default));
        return true;
    });

    internal async Task ReturnFromBalloonClearAsync()
    {
        outbound.Clear();
        var request = new EplpCommandRequest(new(1, 0x0048, 0, 2), 1, 2);
        Assert.True(await Get<ICommandBus>().SendAsync(new GameEplpCommand(new(Connection), request)));
        Assert.NotNull(Get<IOnlineCharacterRuntimeDomainService>().StandingOf(Session));
    }

    internal async Task DispatchBalloonFrameAsync(ushort type, byte[] body, ushort sequence, bool fresh = true)
    {
        outbound.Clear();
        var metadata = new GameMessageMetadata(1, type, 0, sequence)
        { InboundOrdinal = ++balloonOrdinal, SequenceIsFresh = fresh };
        IClientNetworkMessage message = type == 0x04D9
            ? new LuckyBalloonDecoder().Decode(metadata, body)
            : new SendChatDecoder().Decode(metadata, body);
        await Get<INetworkMessageDispatcher>().DispatchAsync(new(Connection), message, default);
    }

    internal async Task ReconnectBalloonPlayerAsync()
    {
        GmTestPlayers.Cleanup(host, Session);
        outbound.Clear();
        await SelectCharacterAsync();
    }

    internal Task<IReadOnlyList<MailView>> ReadInboxAsync() =>
        TestUseCase.ReadAsync(Services, () => Get<IMailboxDomainService>().InboxAsync(Session.CharacterId));

    internal async Task<MailboxAssetProjection> ClaimMailboxAttachmentAsync(long id, ushort sequence)
    {
        var type = (ushort)((uint)ClientMessageType.GameMailboxClaim & ushort.MaxValue);
        var request = new MailboxClaimRequest(new(1, type, 0, sequence), MailboxIds.Attachment(id));
        var claim = await Get<ICommandBus>().SendAsync(new GameMailboxCommand(new(Connection), request));
        Assert.Null(claim.Refusal);
        Assert.Null(claim.Failure);
        return Assert.IsType<MailboxAssetProjection>(claim.Result.Assets);
    }

    internal async Task SignInBalloonGmAgainAsync() => csrf = await host.SignInAsync();
}
