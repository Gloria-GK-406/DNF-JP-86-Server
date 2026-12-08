using System.Buffers.Binary;
using System.Text.Json;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Mail;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

[Trait("Category", "Unit")]
public sealed class MahjongFlowTests
{
    [Fact]
    public async Task Native_entry_and_all_four_rounds_deliver_each_reward_once()
    {
        await using var server = await StartAsync();
        var info = Assert.Single(server.SelectedMessages.OfType<EventInformationMessage>());
        Assert.Contains(info.Information, entry => entry is
            { EventId: MahjongDefinition.EventId, HasDetail: false, LinkKey: "" });
        Assert.Contains(info.Information, entry => entry is
            { EventId: 458, HasDetail: true, LinkKey: "chn mahjong event window/0/0" });
        Assert.Equal(new byte[] { 1, 0 }, Assert.Single(server.SelectedFrames, frame => Type(frame) == 0x0445)[15..]);
        Assert.Empty(await server.MahjongDispatchAsync(0x0456, 1, bodyLength: 14));
        Assert.Empty(await server.MahjongDispatchAsync(0x0456, 1, fresh: false));

        var start = await server.MahjongDispatchAsync(0x0456, 1);
        Assert.Equal(new ushort[] { 0x0446, 0x0456, 0x0445 }, start.Select(Type));
        Assert.Equal(62, start[1][15..].Length);
        Assert.Equal(1, start[1][20]);
        Assert.Equal(new byte[] { 0, 1 }, start[2][15..]);
        var initial = await server.MahjongDayAsync();
        Assert.Equal(1, initial.Spent);
        var initialHand = Assert.IsType<MahjongHand>(initial.Hand);
        Assert.Equal(initialHand.Deck[..13], initialHand.Tiles);
        Assert.Equal(27, initialHand.Deck.Distinct().Count());
        Assert.All(initialHand.Deck.GroupBy(tile => tile), value => Assert.Equal(4, value.Count()));
        AssertRefuse(await server.MahjongDispatchAsync(0x0456, 1), 0x0456);
        AssertRefuse(await server.MahjongDispatchAsync(0x0456, 2), 0x0456);

        await server.ArrangeMahjongDrawAsync([11, 14, 17, 19, 21, 24, 27, 29, 31, 34, 37, 39, 18], 23);
        var draw = await server.MahjongDispatchAsync(0x0457, 0);
        Assert.Equal(new ushort[] { 0x0446, 0x0457 }, draw.Select(Type));
        Assert.Equal(72, draw[0][15..].Length);
        Assert.Equal(23, BinaryPrimitives.ReadInt32LittleEndian(draw[0].AsSpan(15 + 2 + 13 * 4)));
        AssertRefuse(await server.MahjongDispatchAsync(0x0457, 0), 0x0457);
        var badDiscard = Assert.Single(await server.MahjongDispatchAsync(0x0458, 12));
        Assert.Equal(new byte[] { 1, 1, 0, 0, 0 }, badDiscard[15..]);
        Assert.Equal(14, (await server.MahjongDayAsync()).Hand!.Tiles.Length);
        var discard = await server.MahjongDispatchAsync(0x0458, 23);
        Assert.Equal(new ushort[] { 0x0446, 0x0458 }, discard.Select(Type));
        Assert.Equal(new byte[] { 1, 0, 0, 0, 0 }, discard[1][15..]);
        Assert.Equal(13, (await server.MahjongDayAsync()).Hand!.Tiles.Length);

        for (byte round = 1; round <= 4; round++)
        {
            if (round > 1)
            {
                var next = await server.MahjongDispatchAsync(0x0456, round);
                Assert.Equal(new ushort[] { 0x0446, 0x0456 }, next.Select(Type));
                Assert.Equal(round, next[1][20]);
                AssertRefuse(await server.MahjongDispatchAsync(0x0456, round), 0x0456);
            }
            await server.ArrangeMahjongDrawAsync([11, 11, 15, 15, 21, 21, 24, 24, 27, 32, 35, 38, 39], 34);
            var won = await server.MahjongDispatchAsync(0x0457, 0);
            Assert.Equal(new ushort[] { 0x0446, 0x0457 }, won.Select(Type));
            Assert.Equal(1, won[0][15]);
            Assert.Equal(4, won[0][(15 + 58)..].Where(marker => marker > 0).Distinct().Count());
            AssertRefuse(await server.MahjongDispatchAsync(0x0457, 0), 0x0457);
            Assert.Equal(Enumerable.Range(1, round), await server.MahjongMailCountsAsync());
        }

        AssertRefuse(await server.MahjongDispatchAsync(0x0456, 5), 0x0456);
        AssertRefuse(await server.MahjongDispatchAsync(0x0456, 1), 0x0456);
        Assert.Equal(MahjongStage.Finished, (await server.MahjongDayAsync()).Hand!.Stage);
        Assert.Equal(1, (await server.MahjongDayAsync()).Spent);
        var reward = (await server.ReadInboxAsync()).SelectMany(mail => mail.Attachments)
            .First(attachment => attachment.Asset is MailAsset.Stackable { ItemId: 3, Count: 1 });
        await server.ClaimMailboxAttachmentAsync(reward.Id, sequence: 1);
        Assert.Single((await server.ReadInboxAsync()).SelectMany(mail => mail.Attachments),
            attachment => attachment.Id == reward.Id && attachment.Claimed);
    }

    [Fact]
    public async Task Clear_credit_deduplicates_and_loss_cannot_advance_or_pay()
    {
        await using var server = await StartAsync();
        var firstClear = Guid.NewGuid();
        Assert.False(await server.CreditMahjongClearAsync(firstClear));
        Assert.False(await server.CreditMahjongClearAsync(firstClear));
        Assert.False(await server.CreditMahjongClearAsync(Guid.NewGuid(), dungeon: 999));
        Assert.False(await server.CreditMahjongClearAsync(Guid.NewGuid()));
        Assert.True(await server.CreditMahjongClearAsync(Guid.NewGuid()));
        Assert.Equal(3, (await server.MahjongDayAsync()).Clears);
        Assert.Contains(await server.TownReturnAsync(), line =>
            line.Contains(" 0:0445 ", StringComparison.Ordinal) && line.EndsWith("0201", StringComparison.Ordinal));

        await server.MahjongDispatchAsync(0x0456, 1);
        await server.ArrangeMahjongDrawAsync([11, 14, 17, 19, 21, 24, 27, 29, 31, 34, 37, 39, 18], 23, drawsLeft: 1);
        Assert.Equal(2, (await server.MahjongDispatchAsync(0x0457, 0))[0][15]);
        AssertRefuse(await server.MahjongDispatchAsync(0x0456, 2), 0x0456);
        Assert.Empty(await server.MahjongMailCountsAsync());
        Assert.Equal(new byte[] { 0, 1 }, (await server.MahjongDispatchAsync(0x0456, 1))[2][15..]);
        Assert.Equal(2, (await server.MahjongDayAsync()).Spent);

        server.Now = server.Now.AddDays(1);
        AssertRefuse(await server.MahjongDispatchAsync(0x0457, 0), 0x0457);
        Assert.Equal(0, (await server.MahjongDayAsync()).Spent);
        await server.SetAsync("mahjong", EventOperation.Disable);
        AssertRefuse(await server.MahjongDispatchAsync(0x0456, 1), 0x0456);
    }

    [Fact]
    public async Task Gm_can_disable_window_prompt_and_mail_without_disabling_play()
    {
        Assert.False(new MahjongSettings().PromptWindow);
        await using var server = await StartAsync(prompt: false, award: false);
        Assert.Equal(new byte[] { 1, 1 }, Assert.Single(server.SelectedFrames, frame => Type(frame) == 0x0445)[15..]);
        Assert.Equal(3, (await server.MahjongDispatchAsync(0x0456, 1)).Count);
        await server.ArrangeMahjongDrawAsync([11, 11, 15, 15, 21, 21, 24, 24, 27, 32, 35, 38, 39], 34);
        Assert.Equal(1, (await server.MahjongDispatchAsync(0x0457, 0))[0][15]);
        Assert.Empty(await server.MahjongMailCountsAsync());
    }

    [Fact]
    public async Task Patched_Pvf_projects_the_table_only_for_the_active_period()
    {
        var archive = Environment.GetEnvironmentVariable("A21_MAHJONG_PVF");
        if (string.IsNullOrWhiteSpace(archive)) return;
        await using var server = await StartAsync(realArchive: archive);
        var tables = await server.MahjongTableAsync();
        var table = Assert.Single(tables);
        Assert.True(table.Visible);
        Assert.Equal(1486, table.Placement.Position.X);
        Assert.Equal(435, table.Placement.Position.Y);
        Assert.True(table.Placement.FacesLeft);
        Assert.Empty(await server.MahjongTableAsync(changedEventId: 2208));

        Assert.Equal(3, (await server.MahjongDispatchAsync(0x0456, 1)).Count);
        await server.ArrangeMahjongDrawAsync([11, 11, 15, 15, 21, 21, 24, 24, 27, 32, 35, 38, 39], 34);
        Assert.Equal(1, (await server.MahjongDispatchAsync(0x0457, 0))[0][15]);
        var reward = Assert.Single((await server.ReadInboxAsync()).SelectMany(mail => mail.Attachments),
            attachment => attachment.Asset is MailAsset.Stackable { ItemId: 10004875, Count: 1 });
        var inventory = await server.ClaimMailboxAttachmentAsync(reward.Id, sequence: 1);
        Assert.Contains(inventory.Updates, update => update.Core.ItemId == 10004875 && update.Core.Value == 1);

        await server.SetAsync("mahjong", EventOperation.Disable);
        Assert.False(Assert.Single(await server.MahjongTableAsync()).Visible);
    }

    private static async Task<ManagedEventBaselineHost> StartAsync(bool prompt = true, bool award = true, string? realArchive = null)
    {
        var server = await ManagedEventBaselineHost.StartAsync(configureServices: services =>
        {
            ManagedEventBaselineHost.RegisterIsolatedSelection(services);
            if (realArchive is null) services.AddSingleton<IMahjongDefinitionSource, FixtureRules>();
        }, realArchive: realArchive);
        try
        {
            var parameters = JsonSerializer.SerializeToElement(new { promptWindow = prompt, awardTickets = award });
            using var saved = await server.ChangeAsGmAsync(new(MahjongDefinition.EventId, 0, "configure",
                "麻将挑战", "麻将", "", "", "", server.Now.AddHours(-1), server.Now.AddDays(2), parameters));
            Assert.True(saved.IsSuccessStatusCode, await saved.Content.ReadAsStringAsync());
            using var enabled = await server.ChangeAsGmAsync(new(MahjongDefinition.EventId, 1, "enable"));
            Assert.True(enabled.IsSuccessStatusCode, await enabled.Content.ReadAsStringAsync());
            await server.SeedPlayerAsync();
            await server.SelectCharacterAsync();
            return server;
        }
        catch
        {
            await server.DisposeAsync();
            throw;
        }
    }

    private static ushort Type(byte[] frame) => BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1));

    private static void AssertRefuse(IReadOnlyList<byte[]> frames, ushort type)
    {
        var frame = Assert.Single(frames);
        Assert.Equal(type, Type(frame));
        if (type == 0x0456)
        {
            Assert.Equal(1, frame[15]);
            Assert.Equal(1, BinaryPrimitives.ReadInt32LittleEndian(frame.AsSpan(16)));
        }
        else
        {
            Assert.Equal(0, frame[15]);
        }
    }

    private sealed class FixtureRules : IMahjongDefinitionSource
    {
        public ValueTask<MahjongDefinition> ReadAsync(CancellationToken cancellationToken) =>
            ValueTask.FromResult(new MahjongDefinition(17, 5, 3,
                [new(3, 15, 3, 1), new(3, 10, 3, 2), new(3, 8, 3, 3), new(4, 5, 3, 4)]));
    }
}

internal sealed partial class ManagedEventBaselineHost
{
    private ushort mahjongSequence;

    internal async Task<IReadOnlyList<byte[]>> MahjongDispatchAsync(ushort type, byte value, bool fresh = true, int bodyLength = 15)
    {
        var decoder = Services.GetServices<GameMessageDecoderRegistration>().Single(registration =>
            registration.Selector == 1 && registration.Type == type);
        var payload = new byte[bodyLength];
        payload[^1] = value;
        var metadata = new GameMessageMetadata(1, type, 0, ++mahjongSequence)
        {
            InboundOrdinal = mahjongSequence,
            SequenceIsFresh = fresh,
        };
        var message = ((IGameMessageDecoder)Services.GetRequiredService(decoder.DecoderType)).Decode(metadata, payload);
        if (message is null) return [];
        outbound.Clear();
        await Get<INetworkMessageDispatcher>().DispatchAsync(new(Connection), message, default);
        return SelectedFrames.Where(frame =>
            BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) is 0x0445 or 0x0446 or >= 0x0456 and <= 0x0458).ToArray();
    }

    private long MahjongDayStart => Get<IDailyResetRuleService>().PeriodStart(Now).ToUnixTimeSeconds();

    internal Task<IReadOnlyList<TownNpcDisplay>> MahjongTableAsync(int changedEventId = MahjongDefinition.EventId) =>
        TestUseCase.ReadAsync(Services, () => Get<IActivityTownNpcDomainService>().ReadDisplaysAsync(2, 2, changedEventId, Now, default));

    internal async Task<MahjongDay> MahjongDayAsync()
    {
        var configuration = await ReadAsync("mahjong");
        return await Get<IMahjongPersistence>().ReadAsync(Session.AccountId, configuration.Period, MahjongDayStart, default);
    }

    internal Task<bool> CreditMahjongClearAsync(Guid run, int dungeon = 1) =>
        WriteAsync(() => Get<IMahjongDomainService>().RecordClearAsync(Session.AccountId, run, dungeon, 86, Now, default));

    internal async Task ArrangeMahjongDrawAsync(byte[] hand, byte tile, int? drawsLeft = null)
    {
        var state = await MahjongDayAsync();
        var current = Assert.IsType<MahjongHand>(state.Hand);
        Assert.Equal(MahjongStage.Draw, current.Stage);
        var configuration = await ReadAsync("mahjong");
        await WriteAsync(async () =>
        {
            await Get<IMahjongPersistence>().SaveAsync(Session.AccountId, configuration.Period, MahjongDayStart,
                state with { Hand = current with { Tiles = hand, Deck = [tile], DeckIndex = 0, DrawsLeft = drawsLeft ?? current.DrawsLeft } },
                default);
            return true;
        });
    }

    internal async Task<int[]> MahjongMailCountsAsync() =>
        [.. (await TestUseCase.Mailbox(Services).InboxAsync(Session.CharacterId))
            .SelectMany(message => message.Attachments).Select(attachment => attachment.Asset)
            .OfType<MailAsset.Stackable>().Select(asset => asset.Count).Order()];
}
