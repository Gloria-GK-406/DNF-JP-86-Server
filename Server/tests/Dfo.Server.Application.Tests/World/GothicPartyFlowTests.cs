using System.Buffers.Binary;
using Dfo.Pvf;
using Dfo.Pvf.Tokens;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Mail;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Characters;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.Tests.Inventory;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Application.Users;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Mail;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.Parties;
using Dfo.Server.Data.World;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.DungeonEntry;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.World;

public sealed class GothicPartyFlowTests
{
    private const int Heart = 10005031;

    [SkippableFact]
    public async Task Client_minimap_registers_both_NPC_travel_destinations()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        using var content = ContentArchive.CreateContentProvider();
        var towns = content.GetRequiredService<ITownDefinitionSource>();
        var town = await towns.GetAsync(2, default);
        Skip.If(town?.AreaAt(65)?.Operand1 != 114, "Use the PVF produced by PvfGothicPartyEntrancePatch.");

        using var archive = PvfArchive.Open(ContentArchive.Path!);
        var reader = archive.OpenScript("region/minimap/arad.mm");
        var destinations = new List<(int Npc, int Town, int Area, int X, int Y)>();
        var townId = -1;
        var areaId = -1;
        while (reader.Read(out var token))
        {
            if (!token.IsString) continue;
            switch (archive.ResolveString(token.Value))
            {
                case "[town]":
                    townId = ReadIndex(ref reader);
                    break;
                case "[area]":
                    areaId = ReadIndex(ref reader);
                    break;
                case "[npc]":
                    if (reader.TryReadInt32(out var npcId) && npcId is 20078 or 444)
                        destinations.Add((npcId, townId, areaId, ReadInt(ref reader), ReadInt(ref reader) + 30));
                    break;
            }
        }

        Assert.Equal((20078, 2, 65, 510, 270), Assert.Single(destinations, npc => npc.Npc == 20078));
        Assert.Contains((444, 2, 4, 1170, 175), destinations);
        var hall = await towns.GetMapGeometryAsync(town!.AreaAt(65)!.MapPath, default);
        Assert.True(hall!.IsWalkable(510, 270));

        int ReadIndex(ref PvfTokenReader input)
        {
            Assert.True(input.Read(out var index));
            Assert.Equal("[index]", archive.ResolveString(index.Value));
            return ReadInt(ref input);
        }

        static int ReadInt(ref PvfTokenReader input)
        {
            Assert.True(input.TryReadInt32(out var value));
            return value;
        }
    }

    [SkippableFact]
    public async Task Plaza_projects_the_dynamic_cat_and_shop_checks_area_and_event()
    {
        using var fixture = await OpenFixtureAsync();
        var renderer = fixture.Services.GetRequiredService<ActivityTownNpcProjection>();

        async Task<bool[]> VisibilityAsync(EventRefreshReason change)
        {
            var rows = await renderer.ComposeAsync(new ManagedEventClientContext.Refresh(
                fixture.Session, fixture.Clock.GetUtcNow(), change), default);
            var row = Assert.Single(rows);
            var frames = row.Frames.Cast<ActivityNpcDisplayMessage>().ToArray();
            Assert.All(frames, frame =>
            {
                Assert.Equal(20079, frame.Placement.Position.NpcId);
                Assert.Equal(4, frame.Placement.AreaId);
            });
            return frames.Select(frame => frame.Visible).ToArray();
        }

        Assert.Equal<bool>(new[] { false }, await VisibilityAsync(new EventRefreshReason.ConfigurationChanged(2256)));
        await OpenEventAsync(fixture);
        Assert.Equal<bool>(new[] { false, true }, await VisibilityAsync(new EventRefreshReason.ConfigurationChanged(2256)));
        Assert.Equal<bool>(new[] { false, true }, await VisibilityAsync(new EventRefreshReason.ActivationChanged(2256)));
        Assert.Empty(await renderer.ComposeAsync(new ManagedEventClientContext.Refresh(fixture.Session,
            fixture.Clock.GetUtcNow(), new EventRefreshReason.ConfigurationChanged(4130)), default));
        await ChangeEventAsync(fixture, 1, "disable");
        Assert.Equal<bool>(new[] { false }, await VisibilityAsync(new EventRefreshReason.ConfigurationChanged(2256)));

        await fixture.Seed(100, Heart, 3);
        await Send(fixture, 0x0015, Purchase());
        Assert.Equal(3, fixture.Count(Heart));
        Assert.Equal(0, fixture.Count(10005032));
        await ChangeEventAsync(fixture, 2, "enable");
        await Area(fixture, 65, 510);
        Assert.Empty(await renderer.ComposeAsync(new ManagedEventClientContext.Refresh(fixture.Session,
            fixture.Clock.GetUtcNow(), new EventRefreshReason.ActivationChanged(2256)), default));
        await Send(fixture, 0x0015, Purchase());
        Assert.Equal(3, fixture.Count(Heart));
        Assert.Equal(0, fixture.Count(10005032));
        await Area(fixture, 4, 1170);
        var activity = fixture.Services.GetRequiredService<IGothicPartyDungeonDomainService>();
        var now = fixture.Clock.GetUtcNow();
        Assert.False(await activity.CanAccessShopAsync(fixture.Session, 20079, 15, now, default));
        Assert.False(await activity.CanAccessShopAsync(fixture.Session, 444, 1242, now, default));
        await Send(fixture, 0x0015, Purchase());
        Assert.Equal(0, fixture.Count(Heart));
        Assert.Equal(1, fixture.Count(10005032));
    }

    [SkippableFact]
    public async Task Solo_route_enforces_window_and_daily_entries_then_clears_and_exchanges()
    {
        using var fixture = await OpenFixtureAsync();
        var services = fixture.Services;
        var character = fixture.Session.CharacterId;
        var runs = services.GetRequiredService<IDungeonRunQueryDomainService>();
        var fatigue = services.GetRequiredService<ICharacterFatigueDomainService>();
        var fatigueBefore = await fatigue.BalanceOfAsync(character, default);

        await Area(fixture, 65, 100);
        await OpenSelection(fixture);
        await SelectDungeon(fixture);
        Assert.Equal(0xF5, fixture.Sender.Messages.OfType<SelectDungeonRefusal>().Last().ErrorCode);
        await OpenEventAsync(fixture);
        fixture.Clock.Advance(TimeSpan.FromMinutes(10));
        await SelectDungeon(fixture);
        Assert.Equal(0xF5, fixture.Sender.Messages.OfType<SelectDungeonRefusal>().Last().ErrorCode);
        fixture.Clock.Advance(TimeSpan.FromMinutes(50));
        await SelectDungeon(fixture, difficulty: 0);
        Assert.Null(runs.Find(character));
        await SelectDungeon(fixture);
        var first = Assert.IsType<DungeonRunState>(runs.Find(character));
        Assert.Equal(new ItemDeliveryGrant(Heart, 3), Assert.IsType<DungeonRunMode.GothicParty>(first.Layout.Mode).Reward);
        Assert.Equal((byte)55, first.Layout.FixedMonsterLevel);
        await SelectDungeon(fixture);
        Assert.Equal(first.RunId, runs.Find(character)?.RunId);

        await ClearRoomsAsync(fixture);
        await Send(fixture, 0x002E, new byte[53]);
        Assert.True(runs.Find(character)?.IsSettled);
        Assert.Contains(fixture.Sender.Messages, frame => frame.MessageType == ServerMessageType.GameClearDungeonReward);
        Assert.Equal(fatigueBefore, await fatigue.BalanceOfAsync(character, default));
        await ReturnAsync(fixture);
        Assert.Null(runs.Find(character));
        Assert.Equal((byte)65, services.GetRequiredService<IOnlineCharacterRuntimeDomainService>().PositionOf(fixture.Session)?.AreaId);

        var mail = Assert.Single(await HeartMailAsync(fixture, character));
        Assert.Equal(new MailAsset.Stackable(Heart, 3), mail.Asset);
        await Send(fixture, 0x005F, BitConverter.GetBytes(MailboxIds.Attachment(mail.Id)));
        Assert.Equal(3, fixture.Count(Heart));
        await Area(fixture, 4, 1170);
        await Send(fixture, 0x0015, Purchase());
        Assert.Equal(0, fixture.Count(Heart));
        Assert.Equal(1, fixture.Count(10005032));

        await Area(fixture, 65, 510);
        for (var attempt = 0; attempt < 2; attempt++)
        {
            await OpenSelection(fixture);
            await SelectDungeon(fixture);
            Assert.NotNull(runs.Find(character));
            await Send(fixture, 0x002A, []);
            Assert.Null(runs.Find(character));
        }
        Assert.True(Assert.Single(await HeartMailAsync(fixture, character)).Claimed);
        await OpenSelection(fixture);
        await SelectDungeon(fixture);
        Assert.Equal(SelectDungeonRefusal.DailyEntryLimitReached, fixture.Sender.Messages.OfType<SelectDungeonRefusal>().Last().ErrorCode);
        fixture.Clock.Advance(TimeSpan.FromDays(1));
        await OpenSelection(fixture);
        Assert.Equal((byte)3, fixture.Sender.Messages.OfType<DungeonRemainingEntriesMessage>().Last(x => x.DungeonId == 3706).Remaining);
        await SelectDungeon(fixture);
        Assert.NotNull(runs.Find(character));
        Assert.Equal(fatigueBefore, await fatigue.BalanceOfAsync(character, default));
    }

    [SkippableFact]
    public async Task Party_admission_checks_each_level_and_second_reward_failure_rolls_back_the_final_kill()
    {
        using var fixture = await OpenFixtureAsync();
        await OpenEventAsync(fixture);
        var leader = fixture.Session;
        var peerConnection = new NetworkConnectionContext(new("gothic-party-peer"), NetworkEndpointKind.Game, 10011);
        fixture.Sender.Outbound.Connections.Add(peerConnection);
        fixture.Sql("""
            INSERT INTO accounts(account_id,m_id) VALUES(2,'gothic-party-peer');
            UPDATE characters SET account_id=2,slot_index=0 WHERE character_id=2;
            """);
        fixture.SetLevel(49, 2);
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
                .Begin(selected, new CharacterPositionState(2, 4, 1280, 260, 0), 100);
            return selected;
        });

        await Area(fixture, 65, 100);
        await Area(fixture, 65, 100, peerConnection);
        fixture.SetLevel(50, 2);
        if (fixture.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>().PositionOf(peer)?.AreaId != 65)
            await Area(fixture, 65, 100, peerConnection);
        Assert.Equal((byte)65, fixture.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>().PositionOf(peer)?.AreaId);
        TestGameplay.Run(fixture.Services, () =>
        {
            var parties = fixture.Services.GetRequiredService<IPartyService>();
            var scope = new PartyDirectoryScope(11, 2, 65);
            var a = new PartyCharacterSnapshot(leader.AccountId, leader.CharacterId, leader.WireUserId, scope);
            var b = new PartyCharacterSnapshot(peer.AccountId, peer.CharacterId, peer.WireUserId, scope);
            Assert.True(parties.RequestInvite(a, b, new(0, 100, 0, 0)).Succeeded);
            Assert.True(parties.AcceptInvite(b, a).Succeeded);
        });

        var runs = fixture.Services.GetRequiredService<IDungeonRunQueryDomainService>();
        fixture.SetLevel(49, 2);
        await OpenSelection(fixture);
        await SelectDungeon(fixture);
        Assert.Null(runs.Find(leader.CharacterId));
        fixture.SetLevel(60, 2);
        var day = fixture.Services.GetRequiredService<IDailyResetRuleService>().PeriodDay(fixture.Clock.GetUtcNow());
        fixture.Sql($"""
            INSERT INTO character_daily_counters(character_id,counter_key,period,value)
            VALUES(2,'gothic-party.3706.entries:{day:yyyy-MM-dd}','{day:yyyy-MM-dd}',3);
            """);
        await SelectDungeon(fixture);
        Assert.Null(runs.Find(leader.CharacterId));
        Assert.Equal(SelectDungeonRefusal.DailyEntryLimitReached, fixture.Sender.Messages.OfType<SelectDungeonRefusal>().Last().ErrorCode);
        fixture.Sql("DELETE FROM character_daily_counters WHERE character_id=2 AND counter_key LIKE 'gothic-party.3706.entries:%';");
        await SelectDungeon(fixture);
        var run = Assert.IsType<DungeonRunState>(runs.Find(leader.CharacterId));
        Assert.Equal(run.RunId, runs.Find(peer.CharacterId)?.RunId);
        Assert.Equal((byte)60, run.Layout.FixedMonsterLevel);

        await ClearRoomsAsync(fixture, peerConnection);
        Assert.Equal(new MailAsset.Stackable(Heart, 3), Assert.Single(await HeartMailAsync(fixture, leader.CharacterId)).Asset);
        Assert.Equal(new MailAsset.Stackable(Heart, 3), Assert.Single(await HeartMailAsync(fixture, peer.CharacterId)).Asset);
    }

    private static async Task<ShopFixture> OpenFixtureAsync()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        using var content = ContentArchive.CreateContentProvider();
        var towns = content.GetRequiredService<ITownDefinitionSource>();
        var town = await towns.GetAsync(2, default);
        Skip.If(town?.AreaAt(65)?.Operand1 != 114, "Use the PVF produced by PvfGothicPartyEntrancePatch.");
        var plaza = (await towns.GetMapGeometryAsync(town!.AreaAt(4)!.MapPath, default))!;
        var gate = (await towns.GetMapGeometryAsync(town.AreaAt(65)!.MapPath, default))!;
        Assert.Contains(plaza.TransitAreas, x => x.LinkedTownId == 2 && x.LinkedAreaId == 2);
        Assert.DoesNotContain(plaza.TransitAreas, x => x.LinkedTownId == 2 && x.LinkedAreaId == 65);
        Assert.Contains(plaza.NpcPositions!, x => x.NpcId == 444);
        Assert.DoesNotContain(plaza.NpcPositions!, x => x.NpcId == 20079);
        Assert.Single(gate.NpcPositions!, x => x.NpcId == 20078);
        var selectionGate = Assert.Single(gate.TransitAreas);
        Assert.True(selectionGate.IsLocal);
        Assert.True(selectionGate.Bounds.Contains(750, 275));
        Assert.DoesNotContain(gate.NpcPositions!, x => x.NpcId == 20079);

        var fixture = new ShopFixture(services =>
        {
            services.AddSingleton<IItemPlacementDefinitionSource, PvfItemPlacementDefinitionSource>();
            services.AddSingleton<INpcShopDefinitionSource, PvfNpcShopDefinitionSource>();
            services.AddSingleton<ICharacterSkillPointDomainService, CharacterSkillPointDomainService>();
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
        TestGameplay.Run(fixture.Services, () => fixture.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>()
            .Begin(fixture.Session, new CharacterPositionState(2, 4, 1280, 260, 0), 100));
        return fixture;
    }

    private static Task OpenEventAsync(ShopFixture fixture) => ChangeEventAsync(fixture, 0, "enable");

    private static Task ChangeEventAsync(ShopFixture fixture, int revision, string action) =>
        TestGameplay.RunAsync(fixture.Services, async () =>
        {
            var time = fixture.Clock.GetUtcNow();
            var events = fixture.Services.GetRequiredService<IEventManagementDomainService>();
            await using var tx = fixture.Services.GetRequiredService<DomainTransactionScope>().Begin();
            await events.ChangeAsync(new(2256, revision, action), "test", time, default);
            await tx.CommitAsync(default);
        });

    private static byte[] Purchase()
    {
        var body = new byte[16];
        BinaryPrimitives.WriteInt32LittleEndian(body, 10005032);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(4), 1);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(8), 1242);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(12), 20079);
        return body;
    }

    private static async Task ClearRoomsAsync(ShopFixture fixture, NetworkConnectionContext? peer = null)
    {
        var runs = fixture.Services.GetRequiredService<IDungeonRunQueryDomainService>();
        var character = fixture.Session.CharacterId;
        for (byte room = 0; room < 6; room++)
        {
            var current = Assert.IsType<DungeonRunState>(runs.Find(character));
            Assert.Equal(25543 + room, current.CurrentRoomMapId);
            await Send(fixture, 0x0025, new byte[8]);
            if (peer is not null) await Send(fixture, 0x0025, new byte[8], peer);
            var actors = current.CurrentCellState.Actors.Where(x => x.BlocksClear).ToArray();
            Assert.NotEmpty(actors);
            if (room < 5)
            {
                await Move(fixture, (byte)(room + 1));
                Assert.Equal(current.CurrentCell, runs.Find(character)?.CurrentCell);
            }
            switch (room)
            {
                case 0:
                    Assert.Contains(fixture.Sender.Messages.OfType<DungeonRemainingEntriesMessage>(), message =>
                        message.DungeonId == 3706 && message.Remaining == 2);
                    await Kill(fixture, Assert.Single(actors, x => x.Actor.Code == 64846).Sequence);
                    Assert.All(runs.Find(character)!.CurrentCellState.Actors.Where(x => x.Actor.Code == 64845), x => Assert.True(x.IsDead));
                    break;
                case 1:
                    Assert.Equal(new[] { 64847, 64848, 64849, 64850, 64851 }, actors.Select(x => x.Actor.Code).Order().ToArray());
                    foreach (var actor in actors.OrderBy(x => x.Actor.Code)) await Kill(fixture, actor.Sequence);
                    break;
                case 2:
                    await Kill(fixture, Assert.Single(actors, x => x.Actor.Code == 64852).Sequence);
                    break;
                case 3:
                case 4:
                    Assert.Equal(4, actors.Length);
                    Assert.All(actors, x => Assert.Equal(room == 4, x.IsAiCharacter));
                    foreach (var actor in actors) await Kill(fixture, actor.Sequence);
                    break;
                case 5:
                    Assert.Equal(new[] { 64853, 64854 }, actors.Select(x => x.Actor.Code).Order().ToArray());
                    await Kill(fixture, actors[0].Sequence);
                    Assert.False(runs.Find(character)?.ClearOpen);
                    Assert.Empty(await HeartMailAsync(fixture, character));
                    if (peer is not null)
                    {
                        fixture.Sql("""
                            CREATE TRIGGER fail_second_gothic_mail BEFORE INSERT ON mailbox_messages
                            WHEN NEW.receiver_character_id = 2
                            BEGIN SELECT RAISE(ABORT, 'test: second Gothic Party reward failed'); END;
                            """);
                        try
                        {
                            await Assert.ThrowsAsync<SqliteException>(() => Kill(fixture, actors[1].Sequence).AsTask());
                            Assert.False(runs.Find(character)?.ClearOpen);
                            Assert.Empty(await HeartMailAsync(fixture, character));
                            Assert.Empty(await HeartMailAsync(fixture, new(2)));
                        }
                        finally
                        {
                            fixture.Sql("DROP TRIGGER fail_second_gothic_mail;");
                        }
                    }
                    await Kill(fixture, actors[1].Sequence);
                    await Kill(fixture, actors[1].Sequence);
                    break;
            }
            Assert.True(runs.Find(character)?.IsCleared);
            if (room < 5)
            {
                Assert.Empty(await HeartMailAsync(fixture, character));
                await Move(fixture, (byte)(room + 1));
            }
        }
        Assert.True(runs.Find(character)?.ClearOpen);
    }

    private static Task<MailAttachment[]> HeartMailAsync(ShopFixture fixture, CharacterId character) =>
        TestGameplay.RunAsync(fixture.Services, async () =>
        {
            await using var tx = fixture.Services.GetRequiredService<DomainTransactionScope>().Begin(readOnly: true);
            return (await fixture.Services.GetRequiredService<IMailboxDomainService>().InboxAsync(character))
                .SelectMany(mail => mail.Attachments)
                .Where(attachment => attachment.Asset is MailAsset.Stackable { ItemId: Heart }).ToArray();
        });

    private static ValueTask Area(ShopFixture fixture, byte area, short x, NetworkConnectionContext? connection = null)
    {
        var body = new byte[15];
        body[0] = 2;
        body[1] = area;
        BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(2), x);
        BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(4), 250);
        return Send(fixture, 0x0024, body, connection);
    }

    private static ValueTask OpenSelection(ShopFixture fixture) => Send(fixture, 0x000F, new byte[4]);

    private static ValueTask SelectDungeon(ShopFixture fixture, byte difficulty = 2)
    {
        var body = new byte[15];
        BinaryPrimitives.WriteInt32LittleEndian(body, 3706);
        body[4] = difficulty;
        return Send(fixture, 0x0010, body);
    }

    private static ValueTask Move(ShopFixture fixture, byte x)
    {
        var body = new byte[100];
        body[0] = x;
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
