using System.Net;
using System.Text.Json;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Events;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Mail;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.FatigueReward;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.Mailbox;
using Dfo.Server.Protocol.Game.SendChat;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

[Trait("Category", "Unit")]
public sealed class FatigueRewardFlowTests
{
    [Fact]
    public async Task Native_hud_marker_is_sent_only_while_default_fatigue_reward_is_open()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync(
            configureServices: ManagedEventBaselineHost.RegisterIsolatedSelection);
        await server.SeedPlayerAsync();
        var activity = Assert.Single((await server.ListAsGmAsync()).Entries, entry => entry.Type == "fatigue-reward");
        Assert.Equal(30523, activity.EventId);
        var configuration = new EventChange(activity.EventId, 0, "configure", activity.Title, activity.ShortName,
            "", "", "", server.Now.AddMinutes(-1), server.Now.AddHours(1), Parameters(80, 10089840, 1));
        await Change(configuration);
        await Change(new(activity.EventId, 1, "enable"));
        await server.SelectCharacterAsync();

        Assert.Contains((156, false, ""), CalendarRows(server));
        Assert.Contains((30523, true, "fatigue use reward window/0/0"), CalendarRows(server));

        await Change(configuration with { ExpectedRevision = 2, Parameters = Parameters(80, 10089840, 2) });
        Assert.DoesNotContain(CalendarRows(server), row => row.Id == 156);
        Assert.Contains((30523, true, ""), CalendarRows(server));

        await Change(configuration with { ExpectedRevision = 3 });
        Assert.Contains((156, false, ""), CalendarRows(server));
        Assert.Contains((30523, true, "fatigue use reward window/0/0"), CalendarRows(server));

        await Change(new(activity.EventId, 4, "disable"));
        Assert.DoesNotContain(CalendarRows(server), row => row.Id is 156 or 30523);

        async Task Change(EventChange change)
        {
            using var response = await server.ChangeAsGmAsync(change);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            Assert.Equal(1, await server.DrainConfigurationRefreshAsync());
        }

        static JsonElement Parameters(int requiredFatigue, int itemId, int count) =>
            JsonSerializer.SerializeToElement(new { requiredFatigue, itemId, count });
    }

    private static (int Id, bool HasDetail, string LinkKey)[] CalendarRows(ManagedEventBaselineHost server)
    {
        var frame = Assert.Single(server.SelectedFrames, frame => frame[0] == 0 && frame[1] == 0x6C && frame[2] == 0);
        using var reader = new BinaryReader(new MemoryStream(frame[15..]));
        var entries = new (int Id, bool HasDetail, string LinkKey)[reader.ReadUInt16()];
        for (var i = 0; i < entries.Length; i++)
        {
            var id = reader.ReadUInt16();
            _ = reader.ReadUInt32();
            SkipText();
            SkipText();
            var hasDetail = reader.ReadBoolean();
            entries[i] = (id, hasDetail, "");
            if (!hasDetail) continue;
            _ = reader.ReadUInt16();
            SkipText();
            SkipText();
            SkipText();
            _ = reader.ReadUInt64();
            var linkLength = checked((int)reader.ReadUInt32());
            entries[i].LinkKey = System.Text.Encoding.UTF8.GetString(reader.ReadBytes(linkLength));
            SkipText();
            _ = reader.ReadByte();
        }
        return entries;

        void SkipText() => reader.BaseStream.Seek(reader.ReadUInt32(), SeekOrigin.Current);
    }

    [Fact]
    public async Task Native_and_chat_share_the_dungeon_progress_and_one_account_claim_across_characters()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync(configureServices: services =>
        {
            ManagedEventBaselineHost.RegisterIsolatedSelection(services);
            ManagedEventBaselineHost.RegisterEmptyDungeonCells(services);
        });
        await server.SeedPlayerAsync();
        await server.SeedFatigueRewardRecipientAsync();
        await server.SpendForFatigueRewardAsync(1, 1); // A real debit before enable is outside this season.
        await server.ConfigureFatigueRewardAsync(80, 10089840, 1);
        await server.SelectCharacterAsync();
        Assert.Contains(server.SelectedMessages.OfType<EventInformationMessage>().Single().Information,
            item => item.EventId == FatigueRewardEvent.Definition.EventId);
        Assert.Contains(server.SelectedFrames, frame => ManagedEventBaselineHost.IsRewardProgress(frame, [0, 0, 0, 0, 0]));

        await server.SpendForFatigueRewardAsync(1, 79);
        await server.RollBackFatigueRewardSpendingAsync(1);
        Assert.Equal(new FatigueRewardProgress(79, false), await server.RewardProgressAsync(1));
        var beforeThreshold = await server.TownReturnAsync();
        Assert.Contains(beforeThreshold, line => line.Contains(" 0:0239 ", StringComparison.Ordinal)
            && line.EndsWith("4F00000000", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(beforeThreshold, IsReadyNotice);
        var early = await server.DispatchNativeRewardClaimAsync();
        Assert.Contains(early, frame => ManagedEventBaselineHost.IsRewardReply(frame, [0, 1]));
        Assert.Empty(await server.RewardMailAsync(1));

        await server.EnterFatigueRewardDungeonAsync(consumes: true);
        Assert.Equal(new FatigueRewardProgress(80, false), await server.RewardProgressAsync(1));
        var town = await server.TownReturnAsync();
        Assert.Contains(town, line => line.Contains(" 0:0239 ", StringComparison.Ordinal)
            && line.EndsWith("5000000001", StringComparison.Ordinal));
        Assert.Single(town, IsReadyNotice);
        Assert.Empty(await server.RewardMailAsync(1));
        var outside = await server.DispatchNativeRewardClaimAsync();
        Assert.Contains(outside, frame => ManagedEventBaselineHost.IsRewardReply(frame, [0, 1]));
        Assert.Contains(outside, frame => ManagedEventBaselineHost.IsRewardProgress(frame, [80, 0, 0, 0, 1]));
        Assert.Empty(await server.RewardMailAsync(1));

        await server.ConnectFatigueRewardRecipientAsync();
        Assert.Equal(new FatigueRewardProgress(0, false), await server.RewardProgressAsync(2));
        await server.RollBackFatigueRewardClaimAsync();
        Assert.Equal(new FatigueRewardProgress(80, false), await server.RewardProgressAsync(1));
        Assert.Empty(await server.RewardMailAsync(49));
        var success = await server.DispatchNativeRewardClaimAsync();
        var notified = Array.FindIndex(success, frame => ManagedEventBaselineHost.IsRewardProgress(frame, [80, 0, 0, 0, 0]));
        var answered = Array.FindIndex(success, frame => ManagedEventBaselineHost.IsRewardReply(frame, [1]));
        Assert.True(notified >= 0 && notified < answered);
        Assert.Equal(new MailAsset.Stackable(10089840, 1), Assert.Single(await server.RewardMailAsync(49)));
        Assert.Empty(await server.RewardMailAsync(1));
        Assert.Contains(await server.DispatchNativeRewardClaimAsync(), frame => ManagedEventBaselineHost.IsRewardReply(frame, [0, 1]));
        Assert.Contains("今日已领取", await server.DispatchRewardChatAsync("!fatigue claim"));
        Assert.Single(await server.RewardMailAsync(49));
        Assert.DoesNotContain(await server.TownReturnAsync(), IsReadyNotice);

        server.Now = new(2035, 6, 13, 5, 59, 59, TimeSpan.FromHours(8));
        Assert.Equal(new FatigueRewardProgress(80, true), await server.RewardProgressAsync(1));
        server.Now = server.Now.AddSeconds(1);
        Assert.Equal(new FatigueRewardProgress(0, false), await server.RewardProgressAsync(1));
        await server.SpendForFatigueRewardAsync(49, 80);
        Assert.Contains("已寄", await server.DispatchRewardChatAsync("!fatigue claim"));
        Assert.Equal(2, (await server.RewardMailAsync(49)).Length);
    }

    [Fact]
    public async Task Configured_chat_reward_counts_positive_debits_and_stops_at_the_end()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync(configureServices: services =>
            ManagedEventBaselineHost.RegisterEmptyDungeonCells(services));
        await server.SeedPlayerAsync();
        await server.ConfigureFatigueRewardAsync(2, 3033, 3);
        await server.ConnectPlayerAsync();
        await server.EnterFatigueRewardDungeonAsync(consumes: false);
        Assert.Equal(new FatigueRewardProgress(0, false), await server.RewardProgressAsync(1));
        await server.ConnectPlayerAsync(); // New selected generation, outside the fixture run.
        await server.SpendForFatigueRewardAsync(1, 2);
        await server.RefundForFatigueRewardAsync(1, 1);
        Assert.Contains("2/2", await server.DispatchRewardChatAsync("!fatigue"));
        Assert.Contains(await server.DispatchNativeRewardClaimAsync(), frame => ManagedEventBaselineHost.IsRewardReply(frame, [0, 1]));
        Assert.Contains("已寄", await server.DispatchRewardChatAsync("!fatigue claim"));
        Assert.Equal(new MailAsset.Stackable(3033, 3), Assert.Single(await server.RewardMailAsync(1)));
        server.Now = ManagedEventBaselineHost.At.AddDays(2);
        Assert.Contains("未开放", await server.DispatchRewardChatAsync("!fatigue claim"));
        Assert.Single(await server.RewardMailAsync(1));
        var opened = await server.OpenMailboxAsync();
        Assert.Null(opened.Failure);
        var attachment = Assert.Single(Assert.Single(await server.InboxAsync()).Attachments);
        var claimed = await server.ClaimAttachmentAsync(attachment.Id);
        Assert.Equal(0, Assert.IsType<MailboxClaimResponse>(claimed.Reply).Error);
        Assert.NotNull(claimed.Result.Assets);
        var duplicate = await server.ClaimAttachmentAsync(attachment.Id);
        Assert.NotEqual(0, Assert.IsType<MailboxClaimResponse>(duplicate.Reply).Error);
    }

    private static bool IsReadyNotice(string line) => line.Contains(" 0:01F7 ", StringComparison.Ordinal)
        && line.Contains(Convert.ToHexString("疲劳奖励已达标"u8), StringComparison.OrdinalIgnoreCase);

}

internal sealed partial class ManagedEventBaselineHost
{
    internal static void RegisterEmptyDungeonCells(IServiceCollection services) =>
        services.AddSingleton<IDungeonCellFactory, EmptyCells>();

    private sealed class EmptyCells : IDungeonCellFactory
    {
        public ValueTask<DungeonCellSeed> CreateAsync(DungeonCellCreationContext context, CancellationToken token) =>
            ValueTask.FromResult(DungeonCellSeed.CompleteEmpty(context.Cell, context.MapId));
    }

    internal async Task ConfigureFatigueRewardAsync(int required, int itemId, int count)
    {
        var id = FatigueRewardEvent.Definition.EventId;
        var period = new EventChange(id, 0, "configure", "消耗疲劳累计领奖", "疲劳奖励", "", "", "", Now.AddMinutes(-1), Now.AddDays(2),
            JsonSerializer.SerializeToElement(new { requiredFatigue = required, itemId, count }));
        using (var invalid = await ChangeAsGmAsync(period with
        {
            Parameters = JsonSerializer.SerializeToElement(new { requiredFatigue = 0, itemId, count }),
        }))
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using (var configured = await ChangeAsGmAsync(period))
            Assert.True(configured.IsSuccessStatusCode, await configured.Content.ReadAsStringAsync());
        using var enabled = await ChangeAsGmAsync(new(id, 1, "enable"));
        Assert.True(enabled.IsSuccessStatusCode, await enabled.Content.ReadAsStringAsync());
    }

    internal Task SeedFatigueRewardRecipientAsync() => host.ExecuteAsync("""
        INSERT INTO characters(character_id,account_id,name,name_bytes,job,grow_type,level,slot_index)
        VALUES(49,1,'RewardPeer',X'52657761726450656572',1,2,86,4);
        """);

    internal async Task ConnectFatigueRewardRecipientAsync()
    {
        GmTestPlayers.Cleanup(host, Session);
        user = await GmTestPlayers.ConnectAsync(host, 1, TownPort);
        session = GmTestPlayers.Publish(host, user, 1, 49, TownPort);
    }

    internal Task<bool> SpendForFatigueRewardAsync(int character, ushort points) => WriteAsync(async () =>
    {
        await Get<ICharacterFatigueDomainService>().SpendAsync(new(character), points, default);
        return true;
    });

    internal Task<bool> RefundForFatigueRewardAsync(int character, ushort points) => WriteAsync(async () =>
    {
        await Get<ICharacterFatigueDomainService>().RefundAsync(new(character), points, default);
        return true;
    });

    internal Task RollBackFatigueRewardSpendingAsync(int character) => TestGameplay.RunAsync(Services, async () =>
    {
        await using var unit = Get<DomainTransactionScope>().Begin();
        await Get<ICharacterFatigueDomainService>().SpendAsync(new(character), 1, default);
    });

    internal Task RollBackFatigueRewardClaimAsync() => TestGameplay.RunAsync(Services, async () =>
    {
        await using var unit = Get<DomainTransactionScope>().Begin();
        var result = await Get<IFatigueRewardDomainService>().ClaimAsync(Session, native: true, default);
        Assert.Equal(FatigueRewardClaimStatus.Claimed, result.Status);
    });

    internal async Task EnterFatigueRewardDungeonAsync(bool consumes)
    {
        var cell = new MazeCell(0, 0);
        var layout = new DungeonLayout(1, 0, 1, 1, cell, cell, 100, 86,
            new Dictionary<MazeCell, DungeonCellDefinition>(), ConsumesFatigue: consumes);
        var result = await WriteAsync(() => Get<IDungeonVisitDomainService>().TryEnterPreparedPartyAsync(
            [new(Session.AccountId, Session.CharacterId, 0, true)], layout, DungeonEntryFacts.None, default));
        Assert.NotNull(result.Entry);
    }

    internal async Task<FatigueRewardProgress> RewardProgressAsync(int account) =>
        (await Get<IFatigueRewardDomainService>().ReadAsync(new AccountId(account), Now, default)).Progress;

    internal async Task<MailAsset[]> RewardMailAsync(int character) =>
        (await TestUseCase.Mailbox(Services).InboxAsync(new CharacterId(character), default))
        .SelectMany(mail => mail.Attachments).Select(attachment => attachment.Asset).ToArray();

    internal async Task<byte[][]> DispatchNativeRewardClaimAsync()
    {
        outbound.Clear();
        var registration = Assert.Single(Services.GetServices<GameMessageDecoderRegistration>(),
            registration => registration.Selector == 1 && registration.Type == 0x0281);
        var decoder = Assert.IsType<ClaimFatigueRewardDecoder>(Services.GetRequiredService(registration.DecoderType));
        var metadata = new GameMessageMetadata(1, 0x0281, 0, 1);
        Assert.Throws<InvalidDataException>(() => decoder.Decode(metadata, [0]));
        await Get<INetworkMessageDispatcher>().DispatchAsync(new(Connection), decoder.Decode(metadata, []), default);
        return SelectedFrames.ToArray();
    }

    internal async Task<string> DispatchRewardChatAsync(string command)
    {
        outbound.Clear();
        var text = System.Text.Encoding.ASCII.GetBytes(command);
        byte[] payload = [3, 0, 0, 0, 0, 0, 0, (byte)text.Length, 0, 0, 0, .. text];
        var request = Get<SendChatDecoder>().Decode(new(1, 0x0011, 0, 1), payload);
        await Get<INetworkMessageDispatcher>().DispatchAsync(new(Connection), request, default);
        return Assert.Single(outbound.MessagesFor(Connection.ConnectionId).OfType<GameServerNoticeMessage>()).Text;
    }

    internal static bool IsRewardProgress(byte[] frame, byte[] body) => IsRewardFrame(frame, 0, 0x0239, body);
    internal static bool IsRewardReply(byte[] frame, byte[] body) => IsRewardFrame(frame, 1, 0x0281, body);
    private static bool IsRewardFrame(byte[] frame, int family, ushort opcode, byte[] body) =>
        frame[0] == family && Opcode(frame) == opcode && frame.AsSpan(15).SequenceEqual(body);
}
