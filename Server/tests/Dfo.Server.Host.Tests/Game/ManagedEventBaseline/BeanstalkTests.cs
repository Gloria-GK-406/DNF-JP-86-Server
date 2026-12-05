using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Mail;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Mail;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.Beanstalk;
using Dfo.Server.Protocol.Game.BuyItem;
using Dfo.Server.Protocol.Game.CardReward;
using Dfo.Server.Protocol.Game.CompoundItem;
using Dfo.Server.Protocol.Game.DungeonClear;
using Dfo.Server.Protocol.Game.DungeonEntry;
using Dfo.Server.Protocol.Game.DungeonSelection;
using Dfo.Server.Protocol.Game.EntryInventory;
using Dfo.Server.Protocol.Game.FinishLoading;
using Dfo.Server.Protocol.Game.Mailbox;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.MonsterDeath;
using Dfo.Server.Protocol.Game.QuestClearCoupon;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Dfo.Server.Protocol.Game.SelectCharacter;
using Dfo.Server.Protocol.Game.ReturnToSelection;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

[Trait("Category", "Integration")]
public sealed class BeanstalkTests
{
    [PvfFact]
    public async Task Player_earns_leaves_grows_the_vine_defeats_the_foot_and_exchanges_eggs()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync(raidChannel: false,
            configureServices: services =>
            {
                ManagedEventBaselineHost.RegisterIsolatedSelection(services);
                services.AddSessionEntryParticipant<ContainerLeaseEntryParticipant>();
                services.AddSingleton<IExperienceCalculationDomainService, BeanstalkTestExperience>();
            }, realArchive: new PvfContentOptions().ResolveArchivePath()!,
            overrides: new Dictionary<string, string?>
            {
                ["Beanstalk:LeavesPerClear"] = "17",
                ["Beanstalk:NormalEggs"] = "2",
                ["Beanstalk:KronosEggs"] = "2",
                ["Logging:LogLevel:Dfo.Server.Protocol.Game.DungeonEntry"] = "Debug",
            });
        await server.SeedPlayerAsync();
        await Change(new(2334, 0, "configure", "勇士与魔豆", "魔豆", "", "", "",
            server.Now.AddMinutes(-1), server.Now.AddDays(3)));
        await Change(new(2334, 1, "enable"));
        await server.SelectCharacterAsync();

        var eventFrame = Assert.Single(server.SelectedMessages.OfType<EventInformationMessage>());
        var encoded = eventFrame.EncodeBody();
        Assert.Equal(1, encoded[^51]);
        Assert.Equal(2334, BinaryPrimitives.ReadUInt16LittleEndian(encoded.AsSpan(encoded.Length - 50)));
        // The A21 extra-row reader stores word 1 at [ebp-0x44] (the feed item's lookup)
        // and word 3 at [ebp-0x54] (the dungeon lookup).
        Assert.Equal(490001021u, BinaryPrimitives.ReadUInt32LittleEndian(encoded.AsSpan(encoded.Length - 48)));
        Assert.Equal(4122u, BinaryPrimitives.ReadUInt32LittleEndian(encoded.AsSpan(encoded.Length - 40)));
        Assert.Equal(0, Assert.Single(server.SelectedMessages.OfType<BeanstalkStageMessage>()).Stage);
        Assert.False(await server.FeedBeanstalkAsync(64));

        await server.EnterBeanstalkAsync();
        Assert.Null(server.BeanstalkRun());
        await server.BackFromBeanstalkSelectionAsync();
        await server.SendClearResultAsync(dungeonId: 104, practice: true);
        Assert.Empty(await server.BeanstalkMailAsync(490001020));
        await server.RemoveFixtureRunAsync();
        await server.SendClearResultAsync(dungeonId: 104);
        await server.RepeatBeanstalkClearResultAsync();
        var leaves = Assert.Single(await server.BeanstalkMailAsync(490001020));
        Assert.Equal(17, Assert.IsType<MailAsset.Stackable>(leaves.Asset).Count);
        await server.RemoveFixtureRunAsync();

        var leafSlot = await server.ClaimBeanstalkMailAsync(leaves, 490001020);
        Assert.True(await server.UseBeanstalkStackableAsync(leafSlot, repeat: true));
        Assert.Equal(leafSlot, await server.BeanstalkItemSlotAsync(490001020, 13));
        await server.BeanstalkItemSlotAsync(490001021, 1);
        Assert.True(await server.CompoundBeanstalkAsync(leafSlot, 1));
        Assert.False(await server.CompoundBeanstalkAsync(490001021, 3, byProduct: true));
        Assert.True(await server.CompoundBeanstalkAsync(490001021, 2, byProduct: true));
        Assert.False(await server.UseBeanstalkStackableAsync(leafSlot));
        Assert.Equal(leafSlot, await server.BeanstalkItemSlotAsync(490001020, 1));
        var potionSlot = await server.BeanstalkItemSlotAsync(490001021, 4);
        Assert.False(await server.FeedBeanstalkAsync(potionSlot, stale: true));
        for (var expected = 1; expected <= 3; expected++)
        {
            Assert.True(expected == 1
                ? await server.UseBeanstalkStackableAsync(potionSlot, repeat: true)
                : await server.FeedBeanstalkAsync(potionSlot));
            Assert.Equal(expected, await server.BeanstalkStageAsync());
            if (expected == 1)
            {
                await server.ReselectBeanstalkCharacterAsync();
                Assert.Equal(1, server.SelectedMessages.OfType<BeanstalkStageMessage>().Last().Stage);
                Assert.Equal(potionSlot, await server.BeanstalkItemSlotAsync(490001021, 3));
            }
        }
        Assert.False(await server.FeedBeanstalkAsync(potionSlot));
        Assert.False(await server.UseBeanstalkStackableAsync(potionSlot));
        Assert.Equal(potionSlot, await server.BeanstalkItemSlotAsync(490001021, 1));
        var stageFrame = new BeanstalkStageMessage(3).EncodeBody();
        Assert.Equal(37, stageFrame.Length);
        Assert.Equal(3, BinaryPrimitives.ReadInt32LittleEndian(stageFrame.AsSpan(5)));

        await server.EnterBeanstalkAsync(DungeonDifficulty.Adventure);
        Assert.Null(server.BeanstalkRun());
        Assert.Equal(3, await server.BeanstalkStageAsync());
        await server.BackFromBeanstalkSelectionAsync();
        await server.EnterBeanstalkAsync();
        var run = server.BeanstalkRun();
        Assert.True(run is not null, server.BeanstalkDiagnostics());
        Assert.Equal(DungeonRunKind.Beanstalk, run.Layout.Mode.Kind);
        Assert.False(run.Layout.ConsumesFatigue);
        Assert.Equal(0, await server.BeanstalkStageAsync());
        Assert.False(await server.UseBeanstalkStackableAsync(potionSlot));
        Assert.Equal(potionSlot, await server.BeanstalkItemSlotAsync(490001021, 1));
        var foot = Assert.Single(run.CurrentCellState.Actors, actor => actor.BlocksClear);
        Assert.Contains(foot.Actor.Code, new[] { 110252, 110253 });
        Assert.Equal(foot.Actor.Code == 110252 ? 25601 : 25602, run.CurrentRoomMapId);
        await server.KillBeanstalkFootAsync(foot.Sequence);
        Assert.True(server.BeanstalkRun()!.IsCleared);
        var eggs = Assert.Single(await server.BeanstalkMailAsync(490001023));
        Assert.Equal(2, Assert.IsType<MailAsset.Stackable>(eggs.Asset).Count);
        await server.ReturnFromBeanstalkAsync();
        Assert.Null(server.BeanstalkRun());
        Assert.Equal(0, server.SelectedMessages.OfType<BeanstalkStageMessage>().Last().Stage);
        await server.ClaimBeanstalkMailAsync(eggs, 490001023);
        Assert.True(await server.BuyBeanstalkRewardAsync());
        await server.BeanstalkItemSlotAsync(490001016, 1);
        Assert.False(await server.BuyBeanstalkRewardAsync());
        await Change(new(2334, 2, "disable"));
        Assert.Null(await server.BeanstalkStageAsync());
        Assert.False(await server.FeedBeanstalkAsync(potionSlot));

        async Task Change(EventChange change)
        {
            using var response = await server.ChangeAsGmAsync(change);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        }
    }

    private sealed class BeanstalkTestExperience : IExperienceCalculationDomainService
    {
        public ValueTask<ExperienceBreakdown> CalculateAsync(ExperienceCalculationContext context, byte level, CancellationToken ct) =>
            ValueTask.FromResult(new ExperienceBreakdown(Base: 100));
    }
}

internal sealed partial class ManagedEventBaselineHost
{
    private ushort beanstalkSequence = 10;
    private GameMessageMetadata BeanstalkMetadata(ushort type) => new(1, type, 0, ++beanstalkSequence);
    internal async Task<bool> FeedBeanstalkAsync(ushort slot, bool stale = false)
    {
        var body = new byte[18];
        // These bytes have no known semantics in A21. Only its slot can select the debit.
        Array.Fill(body, (byte)0xA5, 0, 14);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(14), slot);
        var metadata = BeanstalkMetadata(0x04C5) with { InboundOrdinal = stale ? 100 : null };
        var request = Assert.IsType<FeedBeanstalkRequest>(new FeedBeanstalkDecoder().Decode(metadata, body));
        return await Get<ICommandBus>().SendAsync(new GameFeedBeanstalkCommand(new(Connection), request));
    }

    internal ValueTask<int?> BeanstalkStageAsync() =>
        Get<IBeanstalkDomainService>().ReadStageAsync(Session.CharacterId, Now, default);

    internal DungeonRunState? BeanstalkRun() => Get<IDungeonRunQueryDomainService>().Find(Session.CharacterId);
    internal string BeanstalkDiagnostics() => string.Join('\n', host.Logs.Messages
        .Where(message => message.Contains("dungeon", StringComparison.OrdinalIgnoreCase)).TakeLast(12));
    internal Task RemoveFixtureRunAsync() => WriteAsync(() =>
        Get<IDungeonRunDepartureDomainService>().EndAsync(Session.CharacterId, BeanstalkRun()!.RunId));

    internal async Task ReselectBeanstalkCharacterAsync()
    {
        var previous = Session;
        Assert.True(await Get<ICommandBus>().SendAsync(new GameReturnToSelectionCommand(new(Connection),
            new(BeanstalkMetadata(0x0007)))));
        Assert.True(await Get<ICommandBus>().SendAsync(new GameSelectCharacterCommand(new(Connection),
            new(BeanstalkMetadata(0x0004), 0))));
        Assert.True(Get<ISelectedSessionDomainService>().TryGetInWorld(previous.CharacterId, out var current));
        Assert.NotEqual(previous, current);
        session = current;
    }

    internal async Task EnterBeanstalkAsync(DungeonDifficulty difficulty = DungeonDifficulty.Normal)
    {
        Assert.True(await Get<ICommandBus>().SendAsync(new GameEnterSelectDungeonCommand(new(Connection),
            new(BeanstalkMetadata(0x000F), 4122))));
        await Get<ICommandBus>().SendAsync(new GameSelectDungeonCommand(new(Connection),
            new(BeanstalkMetadata(0x0010), 4122, difficulty, 0, 0)));
    }

    internal Task<bool> BackFromBeanstalkSelectionAsync() => Get<ICommandBus>().SendAsync(
        new GameBackToVillageCommand(new(Connection), new(BeanstalkMetadata(0x0011)))).AsTask();

    internal Task<bool> RepeatBeanstalkClearResultAsync() => Get<ICommandBus>().SendAsync(
        new GameSetPlayResultCommand(new(Connection), new(BeanstalkMetadata(0x002E), 80))).AsTask();

    internal async Task KillBeanstalkFootAsync(ushort sequence)
    {
        Assert.True(await Get<ICommandBus>().SendAsync(new GameFinishLoadingCommand(new(Connection),
            new(BeanstalkMetadata(0x0025), 0, 0))));
        var death = new MonsterDeathRequest(BeanstalkMetadata(0x0027), sequence, Session.WireUserId);
        Assert.True(await Get<ICommandBus>().SendAsync(new GameMonsterDeathCommand(new(Connection), death)));
        await Get<ICommandBus>().SendAsync(new GameMonsterDeathCommand(new(Connection),
            death with { Metadata = BeanstalkMetadata(0x0027) }));
    }

    internal async Task ReturnFromBeanstalkAsync()
    {
        await RepeatBeanstalkClearResultAsync();
        var bus = Get<ICommandBus>();
        Assert.True(await bus.SendAsync(new GameScoreScrollStateCommand(new(Connection), new(BeanstalkMetadata(0x0045)))));
        Assert.True(await bus.SendAsync(new GameCardSelectRightStateCommand(new(Connection), new(BeanstalkMetadata(0x0046)))));
        var reply = Assert.Single(outbound.MessagesFor(Connection.ConnectionId).OfType<CardSelectRightStateResponse>());
        var frame = Assert.Single(new CardSelectRightStateResponseEncoder().Encode(reply));
        Assert.Equal(Convert.FromHexString("01FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF"), frame[15..]);
        var run = BeanstalkRun()!;
        var returns = Get<IDungeonRunTimerDomainService>();
        Assert.DoesNotContain(run.RunId, returns.FindExpiredClearReturns(Now.AddSeconds(59)));
        Assert.Contains(run.RunId, returns.FindExpiredClearReturns(Now.AddSeconds(60)));
        Assert.True(await Get<ICommandBus>().SendAsync(new GameEplpCommand(new(Connection),
            new(BeanstalkMetadata(0x0048), 1, 0))));
        Assert.DoesNotContain(run.RunId, returns.FindExpiredClearReturns(Now.AddSeconds(60)));
    }

    internal async Task<MailAttachment[]> BeanstalkMailAsync(int item) =>
        (await Get<IMailboxQueryDomainService>().InboxAsync(Session.CharacterId))
        .SelectMany(mail => mail.Attachments)
        .Where(attachment => attachment.Asset is MailAsset.Stackable asset && asset.ItemId == item).ToArray();

    internal async Task<ushort> ClaimBeanstalkMailAsync(MailAttachment attachment, int item)
    {
        var result = await Get<ICommandBus>().SendAsync(new GameMailboxCommand(new(Connection),
            new MailboxClaimRequest(BeanstalkMetadata(0x005F), MailboxIds.Attachment(attachment.Id))));
        Assert.Null(result.Failure);
        var update = Assert.Single(result.Result.Assets!.Updates, row => row.Core.ItemId == item);
        return checked((ushort)A21InventoryLayout.ToGameSlot(update.Slot).Index);
    }

    internal async Task<bool> UseBeanstalkStackableAsync(ushort slot, bool repeat = false)
    {
        var bus = Get<ICommandBus>();
        var body = new byte[19];
        BinaryPrimitives.WriteUInt16LittleEndian(body, slot);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(7), 0x83);
        var metadata = BeanstalkMetadata(0x0204) with { InboundOrdinal = beanstalkSequence, SequenceIsFresh = true };
        var request = QuestClearCouponPayloadCodec.Decode(metadata.WithRawBody(body), body);
        var result = await bus.SendAsync(new GameQuestClearCouponCommand(new(Connection), request));
        if (repeat)
        {
            var repeated = request with { Metadata = request.Metadata with { InboundOrdinal = ++beanstalkSequence, SequenceIsFresh = false } };
            _ = await bus.SendAsync(new GameQuestClearCouponCommand(new(Connection), repeated));
        }
        return result;
    }

    internal Task<bool> CompoundBeanstalkAsync(int source, ushort count, bool byProduct = false)
    {
        var body = new byte[7];
        BinaryPrimitives.WriteInt32LittleEndian(body, source);
        body[4] = byProduct ? (byte)1 : (byte)0;
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(5), count);
        var metadata = BeanstalkMetadata(0x0019) with { InboundOrdinal = beanstalkSequence, SequenceIsFresh = true };
        var request = Assert.IsType<CompoundItemRequest>(new CompoundItemDecoder().Decode(metadata.WithRawBody(body), body));
        return Get<ICommandBus>().SendAsync(new GameCompoundItemCommand(new(Connection), request)).AsTask();
    }

    internal async Task<ushort> BeanstalkItemSlotAsync(int item, int count)
    {
        var matches = await Get<ICharacterBusinessInventoryDomainService>().FindCarriedItemsAsync(Session.CharacterId, item, default);
        var held = Assert.Single(matches!);
        Assert.Equal(count, held.Count);
        return checked((ushort)A21InventoryLayout.ToGameSlot(held.BusinessSlot!.Value).Index);
    }

    internal async Task<bool> BuyBeanstalkRewardAsync()
    {
        var result = await Get<ICommandBus>().SendAsync(new GameBuyItemCommand(new(Connection),
            new(BeanstalkMetadata(0x0015), 490001016, 1, 1272, 20145)));
        return result.Receipt is not null;
    }
}
