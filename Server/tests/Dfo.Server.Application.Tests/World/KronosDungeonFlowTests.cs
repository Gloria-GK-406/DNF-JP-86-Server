using System.Buffers.Binary;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Mail;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Characters;
using Dfo.Server.Application.Events;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.Tests.Inventory;
using Dfo.Server.Application.Tests.Scheduling;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Application.Users;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Mail;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.Parties;
using Dfo.Server.Data.World;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.DungeonEntry;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.World;

public sealed class KronosDungeonFlowTests
{
    [SkippableFact]
    public async Task Normal_entry_clears_all_five_rooms_replays_safely_and_returns_to_the_gate()
    {
        using var fixture = await OpenFixtureAsync();
        var services = fixture.Services;
        var character = fixture.Session.CharacterId;
        var runs = services.GetRequiredService<IDungeonRunQueryDomainService>();
        var fatigue = services.GetRequiredService<ICharacterFatigueDomainService>();
        var fatigueBefore = await fatigue.BalanceOfAsync(character, default);
        await TestScheduledTasks.RunActualAsync(services, "kronos.ticket-refill.online");
        Assert.Equal(0, fixture.Count(10005947));
        Assert.Equal(0, fixture.Count(10005948));

        var select = Selection(4112, 0);
        var locations = services.GetRequiredService<IOnlineCharacterRuntimeDomainService>();
        var npcs = services.GetRequiredService<IActivityTownNpcDomainService>();
        var projection = new ActivityTownNpcProjection(npcs, locations);
        var kronosEventId = KronosEntranceEvent.Definition.EventId;
        var refresh = new ManagedEventClientContext.Refresh(fixture.Session, fixture.Clock.GetUtcNow(),
            new EventRefreshReason.ActivationChanged(kronosEventId));
        await EnableEventAsync(fixture, ThreeKingdomsEntranceEvent.Definition.EventId, "三国副本");
        var eventManagement = services.GetRequiredService<IEventManagementDomainService>();
        var onlyThreeKingdoms = await eventManagement.GetEventInfoListAsync(fixture.Session.AccountId, fixture.Clock.GetUtcNow(), default);
        Assert.Single(onlyThreeKingdoms, entry => entry.EventId == ThreeKingdomsEntranceEvent.NpcVisibilityEventId);
        Assert.DoesNotContain(onlyThreeKingdoms, entry => entry.EventId == KronosEntranceEvent.ClientVisibilityEventId);
        await AssertGateScheduleAsync(open: false);
        Assert.Equal(new byte[] { 2 }, await HermesActionsAsync());
        await Area(fixture, 108, 0);
        Assert.Equal((byte)2, locations.PositionOf(fixture.Session)?.TownId);
        Assert.Equal(0, fixture.Count(10005947));
        await OpenEventAsync(fixture);
        await AssertGateScheduleAsync(open: true);
        var hermes = Assert.Single(await npcs.ReadDisplaysAsync(2, 4, kronosEventId, null, default));
        Assert.True(hermes.Visible);
        Assert.Equal(20091, hermes.Placement.Position.NpcId);
        Assert.Empty(await npcs.ReadDisplaysAsync(2, 0, kronosEventId, null, default));
        Assert.Equal(new byte[] { 2, 1 }, await HermesActionsAsync());
        Assert.Equal(new byte[] { 2, 1 }, await HermesActionsAsync());
        await Area(fixture, 108, 0);
        await Area(fixture, 108, 1);
        Assert.Equal((byte)1, locations.PositionOf(fixture.Session)?.AreaId);
        await Send(fixture, 0x000F, [0, 0, 0, 0]);
        await TestScheduledTasks.RunActualAsync(services, "kronos.ticket-refill.online");
        Assert.Equal(3, fixture.Count(10005947));
        Assert.Equal(3, fixture.Count(10005948));

        async Task<byte[]> HermesActionsAsync()
        {
            var contribution = Assert.Single(await projection.ComposeAsync(refresh, default));
            return contribution.Frames.Select(frame => Assert.IsType<ActivityNpcDisplayMessage>(frame).EncodeBody()[0]).ToArray();
        }

        async Task AssertGateScheduleAsync(bool open)
        {
            var snapshot = await services.GetRequiredService<IEventPlayerProjectionDomainService>()
                .ReadAtAsync(fixture.Session.AccountId, fixture.Clock.GetUtcNow(), default);
            var gateStates = ManagedEventClientProjection.EventBlock(snapshot, [], [])
                .OfType<ScheduledDungeonStateMessage>()
                .Where(message => message.State.DungeonId is 4112 or 4113)
                .Select(message => message.State);
            Assert.Equal([new ScheduledDungeonState(4112, open), new ScheduledDungeonState(4113, open)], gateStates);
        }

        await Send(fixture, 0x0010, select);
        var first = Assert.IsType<DungeonRunState>(runs.Find(character));
        Assert.IsType<DungeonRunMode.Kronos>(first.Layout.Mode);
        Assert.Equal((byte)55, first.Layout.FixedMonsterLevel);
        Assert.Equal(2, fixture.Count(10005947));
        await Send(fixture, 0x0010, select);
        Assert.Equal(first.RunId, runs.Find(character)?.RunId);
        Assert.Equal(2, fixture.Count(10005947));
        await TestScheduledTasks.RunActualAsync(services, "kronos.ticket-refill.online");
        Assert.Equal(2, fixture.Count(10005947));

        await ClearRoomsAsync(fixture, [25551, 25552, 25553, 25554, 25555]);
        await Send(fixture, 0x002E, new byte[53]);
        Assert.True(runs.Find(character)?.IsSettled);
        Assert.Contains(fixture.Sender.Messages, frame => frame.MessageType == ServerMessageType.GameClearDungeonReward);
        await Send(fixture, 0x0045, []);
        Assert.Contains(fixture.Sender.Messages, frame => frame.MessageType == ServerMessageType.GameCardSelectRightState);
        await Send(fixture, 0x0047, [0, 0]);
        Assert.Contains(fixture.Sender.Messages, frame => frame.MessageType == ServerMessageType.GameSelectCard);
        Assert.Equal(0, fixture.Count(10006061));
        Assert.Equal(fatigueBefore, await fatigue.BalanceOfAsync(character, default));
        await ReturnAsync(fixture);
        Assert.Null(runs.Find(character));
        Assert.Equal((byte)108, services.GetRequiredService<IOnlineCharacterRuntimeDomainService>().PositionOf(fixture.Session)?.TownId);
        Assert.Equal(new MailAsset.Stackable(10006061, 3), Assert.Single(await FragmentMailAsync(fixture, character)));
        await Send(fixture, 0x000F, [0, 0, 0, 0]);
        await Send(fixture, 0x0010, select);
        Assert.NotEqual(first.RunId, Assert.IsType<DungeonRunState>(runs.Find(character)).RunId);
        Assert.Equal(1, fixture.Count(10005947));
        await Send(fixture, 0x002A, []);
        Assert.Null(runs.Find(character));
        Assert.Single(await FragmentMailAsync(fixture, character));
        fixture.Clock.Advance(TimeSpan.FromDays(1));
        await TestScheduledTasks.RunActualAsync(services, "kronos.ticket-refill.online");
        await TestScheduledTasks.RunActualAsync(services, "inventory.expiration.online");
        Assert.Equal(3, fixture.Count(10005947));
        Assert.Equal(3, fixture.Count(10005948));
    }

    [SkippableFact]
    public async Task Solo_guild_route_spends_one_ticket_and_mails_six_fragments()
    {
        using var fixture = await OpenFixtureAsync();
        await OpenEventAsync(fixture);
        await Area(fixture, 108, 1);
        await GrantGuildTicketAsync(fixture, fixture.Session);
        await Send(fixture, 0x000F, [0, 0, 0, 0]);
        await Send(fixture, 0x0010, Selection(4113, 2));

        var character = fixture.Session.CharacterId;
        var run = Assert.IsType<DungeonRunState>(fixture.Services.GetRequiredService<IDungeonRunQueryDomainService>().Find(character));
        Assert.Single(run.Participants);
        Assert.Equal(0, fixture.Count(10005948));
        await ClearRoomsAsync(fixture, [25556, 25557, 25558, 25559, 25560]);
        Assert.Equal(new MailAsset.Stackable(10006061, 6), Assert.Single(await FragmentMailAsync(fixture, character)));
    }

    [SkippableFact]
    public async Task Guild_entry_checks_every_member_before_charging_and_pays_each_player_once()
    {
        using var fixture = await OpenFixtureAsync();
        await OpenEventAsync(fixture);
        var leader = fixture.Session;
        var peerConnection = new NetworkConnectionContext(new("kronos-peer"), NetworkEndpointKind.Game, 10011);
        fixture.Sender.Outbound.Connections.Add(peerConnection);
        fixture.Sql("""
            INSERT INTO accounts(account_id,m_id) VALUES(2,'kronos-peer');
            UPDATE characters SET account_id=2,slot_index=0 WHERE character_id=2;
            INSERT INTO guilds(guild_id,name,name_key,promotion,created_at) VALUES(1,'First','first','',0),(2,'Second','second','',0);
            INSERT INTO guild_members(character_id,guild_id,is_leader,joined_at) VALUES(1,1,1,0),(2,2,1,0);
            """);
        fixture.SetLevel(60, 2);
        var peer = TestGameplay.Run(fixture.Services, () =>
        {
            var registry = fixture.Services.GetRequiredService<OnlineStateRegistry>();
            var user = registry.RegisterConnection(peerConnection).OnlineUserId;
            registry.Authenticate(user, new(2));
            var selected = SelectedSessionIdentity.Create(new(2), new(2), peerConnection.ConnectionId,
                registry.GetRequiredUser(user).Generation, 10011);
            registry.Select(selected);
            registry.EnterWorld(selected);
            fixture.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>()
                .Begin(selected, new CharacterPositionState(2, 4, 670, 205, 0), 100);
            fixture.Services.GetRequiredService<ICharacterContainerDomainService>().Register(selected.CharacterId,
                new PersistentItemContainer(ContainerId.ForCharacter(selected.CharacterId, InventoryContainerType.Main),
                    new(InventoryContainerType.Main, 0), fixture.Services.GetRequiredService<IItemDomainStore>(),
                    fixture.Services.GetRequiredService<DomainTransactionScope>(),
                    fixture.Services.GetRequiredService<IItemPlacementRuleService>(),
                    fixture.Services.GetRequiredService<IItemSlotRuleService>()));
            return selected;
        });
        await Area(fixture, 108, 1);
        await Area(fixture, 108, 1, peerConnection);
        await GrantGuildTicketAsync(fixture, leader);
        var select = Selection(4113, 2);
        TestGameplay.Run(fixture.Services, () =>
        {
            var parties = fixture.Services.GetRequiredService<IPartyService>();
            var scope = new PartyDirectoryScope(11, 108, 1);
            var a = new PartyCharacterSnapshot(leader.AccountId, leader.CharacterId, leader.WireUserId, scope);
            var b = new PartyCharacterSnapshot(peer.AccountId, peer.CharacterId, peer.WireUserId, scope);
            Assert.True(parties.RequestInvite(a, b, new(0, 100, 0, 0)).Succeeded);
            Assert.True(parties.AcceptInvite(b, a).Succeeded);
        });
        await Send(fixture, 0x000F, [0, 0, 0, 0]);
        await Send(fixture, 0x0010, select);
        Assert.Equal(SelectDungeonRefusal.MissingPrerequisite, fixture.Sender.Messages.OfType<SelectDungeonRefusal>().Last().ErrorCode);
        Assert.Equal(1, fixture.Count(10005948));

        fixture.Sql("UPDATE guild_members SET guild_id=1,is_leader=0 WHERE character_id=2;");
        await Send(fixture, 0x0010, select);
        Assert.Equal(SelectDungeonRefusal.MissingRequiredItem, fixture.Sender.Messages.OfType<SelectDungeonRefusal>().Last().ErrorCode);
        Assert.Equal(1, fixture.Count(10005948));
        await GrantGuildTicketAsync(fixture, peer);
        await Send(fixture, 0x0010, select);
        var runs = fixture.Services.GetRequiredService<IDungeonRunQueryDomainService>();
        var leaderRun = Assert.IsType<DungeonRunState>(runs.Find(leader.CharacterId));
        Assert.Equal(leaderRun.RunId, runs.Find(peer.CharacterId)?.RunId);
        Assert.Equal((byte)60, leaderRun.Layout.FixedMonsterLevel);
        Assert.Equal(0, fixture.Count(10005948));
        Assert.DoesNotContain(await fixture.Services.GetRequiredService<ICharacterBusinessInventoryDomainService>()
            .GetStore(peer.CharacterId, BusinessInventoryStoreKind.Item).GetContainer(BusinessInventorySpace.Quest)
            .GetAllAsync(default), item => item.ItemId == 10005948);
        await ClearRoomsAsync(fixture, [25556, 25557, 25558, 25559, 25560], peerConnection);
        foreach (var player in new[] { leader, peer })
            Assert.Equal(new MailAsset.Stackable(10006061, 6), Assert.Single(await FragmentMailAsync(fixture, player.CharacterId)));

        await Send(fixture, 0x002E, new byte[53]);
        await ReturnAsync(fixture);
        Assert.Null(runs.Find(leader.CharacterId));
        Assert.Null(runs.Find(peer.CharacterId));
        var attachment = await TestGameplay.RunAsync(fixture.Services, async () =>
        {
            await using var tx = fixture.Services.GetRequiredService<DomainTransactionScope>().Begin(readOnly: true);
            return (await fixture.Services.GetRequiredService<IMailboxDomainService>().InboxAsync(leader.CharacterId))
                .SelectMany(mail => mail.Attachments).Single(item => item.Asset is MailAsset.Stackable { ItemId: 10006061 });
        });
        await Send(fixture, 0x005F, BitConverter.GetBytes(MailboxIds.Attachment(attachment.Id)));
        Assert.Equal(6, fixture.Count(10006061));
        await Area(fixture, 108, 0);
        var purchase = new byte[16];
        BinaryPrimitives.WriteInt32LittleEndian(purchase, 10006062);
        BinaryPrimitives.WriteInt32LittleEndian(purchase.AsSpan(4), 1);
        BinaryPrimitives.WriteInt32LittleEndian(purchase.AsSpan(8), 1252);
        BinaryPrimitives.WriteInt32LittleEndian(purchase.AsSpan(12), 20092);
        await Send(fixture, 0x0015, purchase);
        Assert.Equal(1, fixture.Count(10006061));
        Assert.Equal(1, fixture.Count(10006062));
    }

    private static Task GrantGuildTicketAsync(ShopFixture fixture, SelectedSessionIdentity session) =>
        TestGameplay.RunAsync(fixture.Services, async () =>
        {
            await using var tx = fixture.Services.GetRequiredService<DomainTransactionScope>().Begin();
            await fixture.Services.GetRequiredService<IItemDeliveryDomainService>().GrantToInventoryAsync(
                session.AccountId, session.CharacterId, [new(10005948, 1)], "ticket", default, mailOverflow: false, options: ItemDeliveryOptions.FullInventory);
            await tx.CommitAsync(default);
        });

    private static async Task<ShopFixture> OpenFixtureAsync()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        using var content = ContentArchive.CreateContentProvider();
        var towns = content.GetRequiredService<ITownDefinitionSource>();
        var town = await towns.GetAsync(108, default);
        Skip.If(town?.AreaAt(1)?.Operand1 != 113, "Use the PVF produced by PvfKronosEntrancePatch.");
        var lobby = (await towns.GetMapGeometryAsync(town!.AreaAt(0)!.MapPath, default))!;
        var gate = (await towns.GetMapGeometryAsync(town.AreaAt(1)!.MapPath, default))!;
        Assert.Contains(lobby.TransitAreas, x => x.LinkedTownId == 108 && x.LinkedAreaId == 1);
        Assert.Contains(gate.TransitAreas, x => x.LinkedTownId == 108 && x.LinkedAreaId == 0);

        var fixture = new ShopFixture(services =>
        {
            services.AddSingleton<IItemPlacementDefinitionSource, PvfItemPlacementDefinitionSource>();
            services.AddSingleton<INpcShopDefinitionSource, PvfNpcShopDefinitionSource>();
            services.AddSingleton<ICharacterSkillPointDomainService, CharacterSkillPointDomainService>();
            services.AddSingleton(new ManagedEventDeploymentSwitches(new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["Kronos:EnableTownNpc"] = "true" }).Build()));
        }, useArchive: true);
        fixture.Services.GetRequiredService<IIndependentDropRuleService>().Initialize();
        fixture.Services.GetRequiredService<IExtraDropRuleService>().Initialize();
        fixture.Services.GetRequiredService<IMonsterDeclaredDropRuleService>().Initialize();
        fixture.Services.GetRequiredService<IWorldDropRuleService>().Initialize();
        fixture.SetLevel(55);
        fixture.Sql("""
            INSERT INTO character_condition(character_id,pc_room_state) VALUES(1,0),(2,0);
            INSERT INTO character_pvp_record(character_id) VALUES(1),(2);
            INSERT INTO character_pvp_skill_state(character_id) VALUES(1),(2);
            INSERT INTO character_settings(character_id) VALUES(1),(2);
            INSERT INTO character_expert_job(character_id) VALUES(1),(2);
            """);
        TestGameplay.Run(fixture.Services, () =>
        {
            fixture.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>()
                .Begin(fixture.Session, new CharacterPositionState(2, 4, 670, 205, 0), 100);
        });
        return fixture;
    }

    private static async Task OpenEventAsync(ShopFixture fixture)
    {
        await EnableEventAsync(fixture, KronosEntranceEvent.Definition.EventId, "众神之墓");
        var events = fixture.Services.GetRequiredService<IEventManagementDomainService>();
        var information = await events.GetEventInfoListAsync(fixture.Session.AccountId, fixture.Clock.GetUtcNow(), default);
        Assert.Single(information, entry => entry.EventId == KronosEntranceEvent.ClientVisibilityEventId);
        Assert.DoesNotContain(information, entry => entry.EventId == KronosEntranceEvent.Definition.EventId);
        Assert.False(Assert.Single(information, entry => entry.EventId == 69).HasDetail);
    }

    private static Task EnableEventAsync(ShopFixture fixture, int eventId, string title) => TestGameplay.RunAsync(fixture.Services, async () =>
    {
        var time = fixture.Clock.GetUtcNow();
        var events = fixture.Services.GetRequiredService<IEventManagementDomainService>();
        await using var tx = fixture.Services.GetRequiredService<DomainTransactionScope>().Begin();
        await events.ChangeAsync(new(eventId, 0, "configure", title, title, "", "", "",
            time.AddDays(-1), time.AddDays(2)), "test", time, default);
        await events.ChangeAsync(new(eventId, 1, "enable"), "test", time, default);
        await tx.CommitAsync(default);
    });

    private static async Task ClearRoomsAsync(ShopFixture fixture, int[] mapIds, NetworkConnectionContext? peer = null)
    {
        var runs = fixture.Services.GetRequiredService<IDungeonRunQueryDomainService>();
        var character = fixture.Session.CharacterId;
        MazeCell[] transitions = [new(1, 2), new(1, 1), new(2, 1), new(2, 0)];
        for (var room = 0; room < mapIds.Length; room++)
        {
            var current = Assert.IsType<DungeonRunState>(runs.Find(character));
            Assert.Equal(mapIds[room], current.CurrentRoomMapId);
            await Send(fixture, 0x0025, new byte[8]);
            if (peer is not null) await Send(fixture, 0x0025, new byte[8], peer);
            var actors = current.CurrentCellState.Actors.Where(x => x.BlocksClear).ToArray();
            Assert.NotEmpty(actors);
            var last = room == transitions.Length;
            if (last)
                Assert.Contains(actors, x => x.Actor.Code is 110123 or 110124);
            if (room == 0)
            {
                await Move(fixture, transitions[room]);
                Assert.Equal(current.CurrentCell, runs.Find(character)?.CurrentCell);
            }
            if (last && peer is not null)
            {
                fixture.Sql("""
                    CREATE TRIGGER fail_second_kronos_mail BEFORE INSERT ON mailbox_messages
                    WHEN NEW.receiver_character_id = 2
                    BEGIN SELECT RAISE(ABORT, 'test: second Kronos reward failed'); END;
                    """);
                try
                {
                    await Assert.ThrowsAsync<SqliteException>(() => Kill(fixture, Assert.Single(actors).Sequence).AsTask());
                    Assert.False(runs.Find(character)?.ClearOpen);
                    Assert.Empty(await FragmentMailAsync(fixture, character));
                    Assert.Empty(await FragmentMailAsync(fixture, new(2)));
                }
                finally
                {
                    fixture.Sql("DROP TRIGGER fail_second_kronos_mail;");
                }
            }
            foreach (var actor in actors)
                await Kill(fixture, actor.Sequence);
            Assert.True(runs.Find(character)?.IsCleared);
            await Kill(fixture, actors[^1].Sequence);
            if (!last)
            {
                Assert.Empty(await FragmentMailAsync(fixture, character));
                await Move(fixture, transitions[room]);
            }
        }
        Assert.True(runs.Find(character)?.ClearOpen);
    }

    private static Task<MailAsset.Stackable[]> FragmentMailAsync(ShopFixture fixture, CharacterId character) =>
        TestGameplay.RunAsync(fixture.Services, async () =>
        {
            await using var tx = fixture.Services.GetRequiredService<DomainTransactionScope>().Begin(readOnly: true);
            return (await fixture.Services.GetRequiredService<IMailboxDomainService>().InboxAsync(character))
                .SelectMany(mail => mail.Attachments).Select(attachment => attachment.Asset)
                .OfType<MailAsset.Stackable>().Where(asset => asset.ItemId == 10006061).ToArray();
        });

    private static ValueTask Area(ShopFixture fixture, byte town, byte area, NetworkConnectionContext? connection = null)
    {
        var body = new byte[15];
        body[0] = town;
        body[1] = area;
        BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(2), 594);
        BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(4), 234);
        return Send(fixture, 0x0024, body, connection);
    }

    private static byte[] Selection(int dungeon, byte difficulty)
    {
        var body = new byte[15];
        BinaryPrimitives.WriteInt32LittleEndian(body, dungeon);
        body[4] = difficulty;
        return body;
    }

    private static ValueTask Move(ShopFixture fixture, MazeCell target)
    {
        var body = new byte[100];
        body[0] = checked((byte)target.X);
        body[1] = checked((byte)target.Y);
        return Send(fixture, 0x002D, body);
    }

    private static ValueTask Kill(ShopFixture fixture, ushort actor)
    {
        var body = new byte[62];
        BinaryPrimitives.WriteUInt32LittleEndian(body, actor);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(4), fixture.Session.WireUserId);
        return Send(fixture, 0x0027, body);
    }

    private static async Task ReturnAsync(ShopFixture fixture)
    {
        await Send(fixture, 0x0048, [2, 2]);
        await Send(fixture, 0x0048, [1, 2]);
    }

    private static ValueTask Send(ShopFixture fixture, ushort type, byte[] body, NetworkConnectionContext? connection = null)
    {
        connection ??= fixture.Connection;
        return EffectRequestTransport.SendRaw(fixture, connection,
            new(1, type, 0, EffectRequestTransport.FreshSequence(connection)), body);
    }
}
