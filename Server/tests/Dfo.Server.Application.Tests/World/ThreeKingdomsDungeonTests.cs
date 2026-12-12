using Dfo.Server.Application.Events;
using System.Buffers.Binary;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Tests.Characters;
using Dfo.Server.Application.Characters;
using Dfo.Server.Application.Tests.Inventory;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.Parties;
using Dfo.Server.Data.World;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.BuyItem;
using Dfo.Server.Protocol.Game.DungeonClear;
using Dfo.Server.Protocol.Game.DungeonEntry;
using Dfo.Server.Protocol.Game.DungeonSelection;
using Dfo.Server.Protocol.Game.FinishLoading;
using Dfo.Server.Protocol.Game.Mailbox;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.MonsterDeath;
using Dfo.Server.Protocol.Game.TownProjection;
using Dfo.Server.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.World;

public sealed class ThreeKingdomsDungeonTests
{
    private static readonly TownAreaKey Gate = new(1, 2, 69);
    private static readonly DateTimeOffset Start = new(2026, 12, 2, 21, 56, 0, TimeSpan.Zero);

    [PvfFact]
    public async Task Native_npc_event_identity_and_camp_interaction_follow_the_managed_period()
    {
        using var f = new ShopFixture(services =>
            services.AddSingleton<INpcShopDefinitionSource, PvfNpcShopDefinitionSource>(), useArchive: true);
        SeedTownProfiles(f);
        var services = f.Services;
        var dispatch = new NetworkDispatchContext(f.Connection);
        var move = services.GetRequiredService<SetUserAreaHandler>();
        var runtime = services.GetRequiredService<IOnlineCharacterRuntimeDomainService>();
        var manager = services.GetRequiredService<IEventManagementDomainService>();
        var projection = services.GetRequiredService<IEventPlayerProjectionDomainService>();
        var refresh = services.GetServices<INotificationHandler<EventsChanged>>().OfType<EventsChangedHandler>().Single();
        var recipient = new NotificationRecipient(f.Session.CharacterId, f.Session.ConnectionId, f.Session);
        var startsAt = f.Clock.GetUtcNow().AddMinutes(5);
        var endsAt = startsAt.AddMinutes(10);
        var eventId = ThreeKingdomsEntranceEvent.Definition.EventId;
        var npcEventId = ThreeKingdomsEntranceEvent.NpcVisibilityEventId;
        var shops = services.GetRequiredService<INpcShopDomainService>();

        await TestGameplay.RunAsync(services, () => TestUseCase.RunAsync(services, async () =>
        {
            var now = f.Clock.GetUtcNow();
            await manager.ChangeAsync(new(eventId, 0, "configure", "三国", "三国", "", "", "", startsAt, endsAt),
                "test", now, default);
            return await manager.ChangeAsync(new(eventId, 1, "enable"), "test", now, default);
        }));

        await MoveTo(0);
        Assert.Equal((byte)0, Area());
        await AssertEventProjection(false);
        await MoveTo(69);
        Assert.Equal((byte)0, Area());

        f.Clock.Advance(TimeSpan.FromMinutes(5));
        await AssertEventProjection(true);
        await MoveTo(69);
        Assert.Equal((byte)0, Area());

        f.Sql($"UPDATE characters SET level=50,exp={f.ExperienceForLevel(50)} WHERE character_id=1");
        await MoveTo(2);
        Assert.Equal((byte)2, Area());
        await MoveTo(69);
        Assert.Equal((byte)2, Area());
        await MoveTo(0);
        await MoveTo(69);
        Assert.Equal((byte)69, Area());
        Assert.Equal(NpcShopRejection.None, await ShopAccess());

        f.Clock.Advance(TimeSpan.FromMinutes(10));
        await AssertEventProjection(false);
        Assert.Equal(NpcShopRejection.ShopUnavailable, await ShopAccess());
        await MoveTo(0);
        Assert.Equal((byte)0, Area());
        await MoveTo(69);
        Assert.Equal((byte)0, Area());

        byte? Area() => runtime.StandingOf(f.Session)?.Area.AreaId;

        async Task MoveTo(byte area) =>
            await move.HandleAsync(dispatch, new SetUserAreaRequest(GameMessageMetadata.Empty, 2, area, 400, 234), default);

        async Task<NpcShopRejection> ShopAccess() => (await shops.PurchaseCountsAsync(f.Session,
            ThreeKingdomsDungeonRuleService.CampNpc, f.Clock.GetUtcNow(), default)).Rejection;

        async Task AssertEventProjection(bool open)
        {
            var now = f.Clock.GetUtcNow();
            var state = await projection.ReadAtAsync(f.Session.AccountId, now, default);
            var entry = Assert.Single(ManagedEventClientProjection.EventBlock(state, [], []).OfType<EventInformationMessage>());
            var onlineFrames = await refresh.ComposeAsync(recipient, new(new EventRefreshReason.ActivationChanged(eventId)), default);
            var online = Assert.Single(onlineFrames.OfType<EventInformationMessage>());
            Assert.Equal(entry.EncodeBody(), online.EncodeBody());
            Assert.DoesNotContain(entry.Information, row => row.EventId == eventId);
            var identity = entry.Information.Where(row => row.EventId == npcEventId).ToArray();
            if (open)
                Assert.Equal(new byte[] { 1, 0, 0x13, 0x10, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 },
                    new EventInformationMessage([Assert.Single(identity)]).EncodeBody());
            else
                Assert.Empty(identity);
        }
    }

    [PvfTheory]
    [InlineData(4115, 4116, 2, 1, 1)]
    [InlineData(4117, 4118, 4, 0, 4)]
    public async Task Public_handlers_enter_the_archive_gate_clear_rescue_return_and_spend_the_mailed_crests(
        int rescue, int castle, int crests, byte normalProgress, byte mask)
    {
        using var f = new ShopFixture(services =>
        {
            services.AddSingleton<IDungeonExperienceProgressionPolicySource, PvfDungeonExperienceProgressionPolicySource>();
            services.AddSingleton<IItemPlacementDefinitionSource, PvfItemPlacementDefinitionSource>();
            services.AddSingleton<INpcShopDefinitionSource, PvfNpcShopDefinitionSource>();
            services.AddSingleton<ICharacterSkillPointDomainService, CharacterSkillPointDomainService>();
        }, useArchive: true);
        var services = f.Services;
        InitializeDrops(services);
        SeedTownProfiles(f);
        f.Sql($"UPDATE characters SET level=50,exp={f.ExperienceForLevel(50)} WHERE character_id=1");
        await TestGameplay.RunAsync(services, async () =>
        {
            var events = services.GetRequiredService<IEventManagementDomainService>();
            var now = f.Clock.GetUtcNow();
            var scope = services.GetRequiredService<Dfo.Server.Application.Transactions.DomainTransactionScope>();
            await using var tx = scope.Begin();
            await events.ChangeAsync(new(2285, 0, "configure", "三国副本", "三国", "", "", "",
                now.AddHours(-1), now.AddHours(1)), "test", now, default);
            await events.ChangeAsync(new(2285, 1, "enable"), "test", now, default);
            await tx.CommitAsync(default);
        });

        var dispatch = new NetworkDispatchContext(f.Connection);
        var atGate = new SetUserAreaRequest(GameMessageMetadata.Empty, 2, 69, 400, 234);
        var towns = services.GetRequiredService<ITownDefinitionSource>();
        var gate = (await towns.GetAsync(2, default))!.AreaAt(69)!;
        Assert.Equal(108, gate.Operand1);
        Assert.Contains(20119, await towns.GetNpcIdsAsync(gate.MapPath, default));
        var move = services.GetRequiredService<SetUserAreaHandler>();
        await move.HandleAsync(dispatch, new SetUserAreaRequest(GameMessageMetadata.Empty, 2, 0, 400, 234), default);
        await move.HandleAsync(dispatch, atGate, default);
        Assert.Equal((byte)69, services.GetRequiredService<IOnlineCharacterRuntimeDomainService>().StandingOf(f.Session)?.Area.AreaId);
        await services.GetRequiredService<EnterSelectDungeonHandler>().HandleAsync(dispatch,
            new EnterSelectDungeonRequest(GameMessageMetadata.Empty, 0), default);
        Assert.Equal((byte)69, services.GetRequiredService<IDungeonEntryIntentDomainService>().Find(f.Session)?.SelectionOrigin?.AreaId);
        await QueryProgress();
        Assert.Equal(new byte[] { 108, 0, 0, 0, 0, 0, 0, 0, 0 }, LastProgress());
        var select = services.GetRequiredService<SelectDungeonHandler>();
        var runs = services.DungeonRuns();
        await select.HandleAsync(dispatch, new SelectDungeonRequest(GameMessageMetadata.Empty, castle, 0, 0, 0), default);
        Assert.Null(runs.Find(f.Session.CharacterId));
        await select.HandleAsync(dispatch, new SelectDungeonRequest(GameMessageMetadata.Empty, rescue, 0, 0, 0), default);
        var started = Assert.IsType<DungeonRunState>(runs.Find(f.Session.CharacterId));
        Assert.Equal(rescue, started.Layout.DungeonId);
        Assert.Equal((byte?)50, started.Layout.FixedMonsterLevel);
        var moving = services.GetRequiredService<MoveMapHandler>();
        var loading = services.GetRequiredService<FinishLoadingHandler>();
        var killing = services.GetRequiredService<MonsterDeathHandler>();
        MonsterDeathRequest? lastDeath = null;
        foreach (var cell in Route(started.Layout))
        {
            if (runs.Find(f.Session.CharacterId)!.CurrentCell != cell)
                await moving.HandleAsync(dispatch, new MoveMapRequest(GameMessageMetadata.Empty, cell.X, cell.Y, 0, 0), default);
            var room = runs.Find(f.Session.CharacterId)!;
            Assert.Equal(cell, room.CurrentCell);
            await loading.HandleAsync(dispatch, new FinishLoadingRequest(GameMessageMetadata.Empty, 0, 0), default);
            foreach (var actor in room.CurrentCellState.Actors.Where(actor => actor.BlocksClear).OrderBy(actor => actor.Actor.IsBoss))
            {
                lastDeath = new(GameMessageMetadata.Empty, actor.Sequence, f.Session.WireUserId);
                await killing.HandleAsync(dispatch, lastDeath, default);
            }
        }
        Assert.True(runs.Find(f.Session.CharacterId)!.ClearOpen);
        Assert.NotNull(lastDeath);
        await killing.HandleAsync(dispatch, lastDeath, default);
        Assert.Equal(crests, f.Scalar("SELECT SUM(item_count) FROM mailbox_attachments WHERE item_template_id=490000132"));
        await services.GetRequiredService<SetPlayResultHandler>().HandleAsync(dispatch,
            new SetPlayResultRequest(GameMessageMetadata.Empty, 80), default);
        var settled = Assert.IsType<DungeonRunState>(runs.Find(f.Session.CharacterId));
        Assert.True(settled.IsSettled);
        var cards = Assert.IsType<ClearRewardCardSet>(settled.ClearRewardCards);
        Assert.Equal(4, cards.Free.Slots.Count);
        Assert.All(cards.Free.Slots, slot => Assert.Null(slot.Item));
        Assert.Equal(0, cards.Free.Gold);
        Assert.Empty(cards.Paid.Slots);
        Assert.Null(cards.BlackDiamond);
        await SendCardRequest(0x0045, []);
        Assert.True(runs.Find(f.Session.CharacterId)!.CardLayoutOpen);
        Assert.Contains(f.Sender.Outbound.Frames, frame => IsCmd(frame, 0x0046));
        await SendCardRequest(0x0047, [0, 0]);
        Assert.True(runs.Find(f.Session.CharacterId)!.ClearRewardCards!.IsClaimed(ClearRewardCardKind.Free, 0));
        Assert.Contains(f.Sender.Outbound.Frames, frame => IsCmd(frame, 0x0047));
        Assert.Equal(crests, f.Scalar("SELECT SUM(item_count) FROM mailbox_attachments WHERE item_template_id=490000132"));
        await services.GetRequiredService<EplpCommandHandler>().HandleAsync(dispatch,
            new EplpCommandRequest(GameMessageMetadata.Empty, 1, 2), default);
        Assert.Null(runs.Find(f.Session.CharacterId));
        await QueryProgress();
        Assert.Equal(new byte[] { 108, 0, 0, 0, normalProgress, mask, 0, 0, 0 }, LastProgress());
        var attachment = f.Scalar("SELECT attachment_id FROM mailbox_attachments WHERE item_template_id=490000132");
        await services.GetRequiredService<MailboxClaimHandler>().HandleAsync(dispatch,
            new MailboxClaimRequest(GameMessageMetadata.Empty, MailboxIds.Attachment(attachment)), default);
        Assert.Equal(0, f.Sender.Messages.OfType<MailboxClaimResponse>().Last().Error);
        Assert.Equal(1, f.Scalar($"SELECT claimed_flag FROM mailbox_attachments WHERE attachment_id={attachment}"));
        await services.GetRequiredService<BuyItemHandler>().HandleAsync(dispatch,
            new BuyItemRequest(GameMessageMetadata.Empty, 490000183, 1, 1264, 20119), default);
        Assert.Equal(0, f.Sender.Messages.OfType<BuyItemResponse>().Last().ErrorCode);
        Assert.Equal(1, f.Count(490000183));

        ValueTask QueryProgress() => EffectRequestTransport.SendRaw(f,
            new(1, 0x035D, 0, EffectRequestTransport.FreshSequence(f)), [108, 0, 0, 0]);

        ValueTask SendCardRequest(ushort type, byte[] body) => EffectRequestTransport.SendRaw(f,
            new(1, type, 0, EffectRequestTransport.FreshSequence(f)), body);

        static bool IsCmd(byte[] frame, ushort type) => frame[0] == 1
            && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == type;

        byte[] LastProgress() => f.Sender.Outbound.Frames.Last(frame =>
            frame[0] == 0 && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == 0x025B)[15..];
    }

    private static void SeedTownProfiles(ShopFixture f) => f.Sql("""
        INSERT INTO character_condition(character_id,pc_room_state) VALUES(1,0),(2,0);
        INSERT INTO character_pvp_record(character_id) VALUES(1),(2);
        INSERT INTO character_pvp_skill_state(character_id) VALUES(1),(2);
        INSERT INTO character_settings(character_id) VALUES(1),(2);
        INSERT INTO character_expert_job(character_id) VALUES(1),(2);
        """);

    [PvfTheory]
    [InlineData(false, false, 4115, 4116, 111008, 111006, 2)]
    [InlineData(true, false, 4117, 4118, 111014, 111005, 4)]
    [InlineData(true, true, 4117, 4118, 111014, 111005, 4)]
    public async Task Real_content_routes_from_locked_castle_through_both_bosses_and_pays_once(
        bool guildMode, bool grouped, int rescue, int castle, int rescueBoss, int castleBoss, int crests)
    {
        var clock = new Clock();
        await using var fixture = NewFixture(clock);
        await fixture.SeedAsync();
        InitializeDrops(fixture.Services);
        var players = grouped ? new[] { fixture.Session, fixture.EnterWorld(2, 72, "three-kingdoms-peer") }
            : [fixture.Session];
        var participants = players.Select((p, slot) => new DungeonRunParticipant(p.AccountId, p.CharacterId,
            (byte)slot, slot == 0)).ToArray();
        var context = new DungeonEntryContext(rescue, DungeonEntryFacts.None with
        {
            Intent = DungeonEntryIntent.Interactive with { SelectionOrigin = Gate },
        }, 0, 0, participants);
        var services = fixture.Services;
        var leader = players[0].CharacterId;
        var runs = services.DungeonRuns();
        var visit = services.GetRequiredService<IDungeonVisitDomainService>();
        var deaths = services.GetRequiredService<IMonsterDeathDomainService>();
        var quota = services.GetRequiredService<IUsageQuotaDomainService>();
        var reset = services.GetRequiredService<IDailyResetRuleService>();
        var day = reset.PeriodDay(clock.Now);
        var activity = services.GetRequiredService<IEventManagementDomainService>();
        var intents = services.GetRequiredService<IDungeonEntryIntentDomainService>();

        await TestGameplay.RunAsync(services, async () =>
        {
            foreach (var player in players) intents.Record(player, context.Facts.Intent);
            services.GetRequiredService<ITownTransitDomainService>().LeaveTown(players, TownAreaDepartureReason.DungeonSelection);
            Assert.Equal(DungeonEntryFailure.OutsideOpeningHours, (await Enter(context)).Failure);
            await using (var tx = fixture.Scope.Begin())
            {
                await activity.ChangeAsync(new(2285, 0, "configure", "三国副本", "三国", "", "", "",
                    clock.Now.AddDays(-1), clock.Now.AddDays(1)), "test", clock.Now, default);
                await activity.ChangeAsync(new(2285, 1, "enable"), "test", clock.Now, default);
                await tx.CommitAsync(default);
            }
        });

        if (grouped)
        {
            fixture.Sql("""
                INSERT INTO guilds(guild_id,name,name_key,promotion,created_at) VALUES(1,'One','one','',0),(2,'Two','two','',0);
                INSERT INTO guild_members(character_id,guild_id,is_leader,joined_at) VALUES(71,1,1,0),(72,2,1,0);
                """);
            TestGameplay.Run(services, () =>
            {
                var party = services.GetRequiredService<IPartyService>();
                var scope = new PartyDirectoryScope(11, 1, 1);
                var first = new PartyCharacterSnapshot(players[0].AccountId, leader, players[0].WireUserId, scope);
                var second = new PartyCharacterSnapshot(players[1].AccountId, players[1].CharacterId, players[1].WireUserId, scope);
                Assert.True(party.RequestInvite(first, second, new(0, 0, 0, 0)).Succeeded);
                Assert.True(party.AcceptInvite(second, first).Succeeded);
            });
            Assert.Equal((byte)1, (await Enter(context)).BlockedSlot);
            fixture.Sql("UPDATE guild_members SET guild_id=1,is_leader=0 WHERE character_id=72");
        }

        Assert.Equal(DungeonEntryFailure.MissingPrerequisite, (await Enter(context with
        {
            Facts = context.Facts with { Intent = DungeonEntryIntent.Interactive with { SelectionOrigin = new TownAreaKey(1, 2, 2) } },
        })).Failure);
        Assert.Equal(DungeonEntryFailure.MissingOrdinaryMapOpening, (await Enter(context with { DungeonId = castle })).Failure);
        Assert.Null(await quota.ReadAsync(leader, UsageQuotaKey.ThreeKingdoms(castle, day), default));
        await Clear(rescue, rescueBoss, injectRewardFailure: grouped);
        Assert.Equal(DungeonEntryFailure.AlreadyInDungeon, (await Enter(context)).Failure);
        await Exit();
        await Clear(castle, castleBoss);
        await Exit();

        foreach (var player in players)
        {
            Assert.Equal(crests * 2, CrestCount(player.CharacterId));
            foreach (var dungeon in new[] { rescue, castle })
                Assert.Equal(1, (await quota.ReadAsync(player.CharacterId, UsageQuotaKey.ThreeKingdoms(dungeon, day), default))?.UsedCount);
            Assert.Equal(0, (await services.GetRequiredService<ICharacterFatigueDomainService>()
                .BalanceOfAsync(player.CharacterId, default)).Used);
        }

        for (var i = 0; i < 2; i++)
        {
            var entry = await Enter(context);
            Assert.True(entry.Entry is not null, $"{entry.Failure}: {entry.Detail}");
            await Exit();
        }
        Assert.Equal(DungeonEntryFailure.DailyEntryLimitReached, (await Enter(context)).Failure);
        Assert.Equal(crests * 2, CrestCount(leader));

        await using var reopened = NewFixture(clock, fixture.Path);
        var activityDungeon = reopened.Services.GetRequiredService<IThreeKingdomsDungeonDomainService>();
        Assert.Equal(0, Assert.Single(await activityDungeon.ReadRemainingAsync(leader, clock.Now, default),
            row => row.DungeonId == rescue).Remaining);
        Assert.Equal(guildMode ? new ThreeKingdomsProgress(0, 12) : new ThreeKingdomsProgress(2, 3),
            await activityDungeon.ReadProgressAsync(leader, clock.Now, default));
        clock.Now = clock.Now.AddMinutes(10);
        Assert.NotEqual(day, reset.PeriodDay(clock.Now));
        Assert.All(await activityDungeon.ReadRemainingAsync(leader, clock.Now, default), row => Assert.Equal(3, row.Remaining));
        Assert.Equal(new ThreeKingdomsProgress(0, 0), await activityDungeon.ReadProgressAsync(leader, clock.Now, default));
        Assert.Equal(DungeonEntryFailure.MissingOrdinaryMapOpening, (await Enter(context with { DungeonId = castle })).Failure);
        Assert.NotNull((await Enter(context)).Entry);

        ValueTask<DungeonEntryAttempt> Enter(DungeonEntryContext entry) => DungeonEntryRouteDriver.EnterAsync(services, entry);

        Task Exit() => TestGameplay.RunAsync(services, async () =>
        {
            await using var tx = fixture.Scope.Begin();
            var leaving = await services.GetRequiredService<IDungeonRunDepartureDomainService>()
                .EndRunAsync(runs.Find(leader)!.RunId);
            Assert.Equal(players.Length, leaving.Count);
            await tx.CommitAsync(default);
        });

        int CrestCount(CharacterId player) => fixture.Scalar($"""
            SELECT COALESCE(SUM(a.item_count),0) FROM mailbox_attachments a
            JOIN mailbox_messages m USING(message_id)
            WHERE m.receiver_character_id={player.Value} AND a.item_template_id=490000132
            """);

        Task Clear(int dungeon, int expectedBoss, bool injectRewardFailure = false) => TestGameplay.RunAsync(services, async () =>
        {
            var entry = await Enter(context with { DungeonId = dungeon });
            Assert.True(entry.Entry is not null, $"{entry.Failure}: {entry.Detail}");
            Assert.Equal(DungeonRunKind.ThreeKingdoms, entry.Entry.Layout.Mode.Kind);
            var seen = new List<int>();
            foreach (var cell in Route(entry.Entry.Layout))
            {
                var current = runs.Find(leader)!;
                if (current.CurrentCell != cell)
                {
                    await using var move = fixture.Scope.Begin();
                    var result = await visit.TryMoveAsync(leader, current, cell, default);
                    Assert.True(result.Visit is not null, $"{current.CurrentRoomMapId} -> {cell}: {result.Failure}");
                    await move.CommitAsync(default);
                }
                current = runs.Find(leader)!;
                foreach (var player in players) runs.TryMarkParticipantReady(player.CharacterId, current.RunId, current.RoomVersion);
                var actors = current.CurrentCellState.Actors.Where(actor => actor.BlocksClear)
                    .OrderBy(actor => actor.Actor.IsBoss).ToArray();
                seen.AddRange(actors.Select(actor => actor.Actor.Code));
                if (dungeon == 4118 && actors.Any(actor => actor.Actor.Code == 111013))
                {
                    await using var attempt = fixture.Scope.Begin();
                    var denied = await visit.TryMoveAsync(leader, current, current.Layout.BossCell, default);
                    Assert.Null(denied.Visit);
                    Assert.Equal(cell, runs.Find(leader)!.CurrentCell);
                }
                if (current.IsBossRoom)
                    Assert.Contains(actors, actor => actor.Actor.Code == expectedBoss && actor.Actor.Level == 85);
                foreach (var actor in actors)
                {
                    var request = new MonsterDeathSettlementRequest(players[0], players, current.RunId, current.RoomVersion, actor.Sequence);
                    var final = current.IsBossRoom && actor == actors[^1];
                    if (final && injectRewardFailure)
                    {
                        fixture.Sql("""
                            CREATE TRIGGER fail_three_kingdoms_mail BEFORE INSERT ON mailbox_messages
                            WHEN NEW.receiver_character_id=72 BEGIN SELECT RAISE(ABORT,'test mail failure'); END
                            """);
                        var failure = await Assert.ThrowsAsync<SqliteException>(() => Settle(request, players.Length));
                        Assert.Contains("test mail failure", failure.Message);
                        Assert.All(players, player => Assert.Equal(0, CrestCount(player.CharacterId)));
                        Assert.Null(await quota.ReadAsync(leader, UsageQuotaKey.ThreeKingdomsClear(dungeon, day), default));
                        fixture.Sql("DROP TRIGGER fail_three_kingdoms_mail");
                    }
                    await Settle(request, players.Length);
                    if (final) await Settle(request, 0);
                }
                if (!current.IsBossRoom)
                    Assert.False(runs.Find(leader)!.ClearOpen);
            }
            if (dungeon == 4118)
                Assert.InRange(seen.IndexOf(111013), 0, seen.IndexOf(111005) - 1);
            var cleared = runs.Find(leader)!;
            var clear = services.GetRequiredService<IDungeonClearDomainService>();
            Assert.NotNull(await clear.TryOpenClearAsync(players[0].AccountId, leader, cleared.RunId, cleared.RoomVersion, default));
            Assert.True(runs.Find(leader)!.ClearOpen);
        });

        async Task Settle(MonsterDeathSettlementRequest request, int expected)
        {
            await using var tx = fixture.Scope.Begin();
            var result = await TestEffectFootprints.Run(players, cap => deaths.SettleAsync(request, cap, default));
            Assert.Equal(expected, result.Participants.Count);
            await tx.CommitAsync(default);
        }
    }

    private static IEnumerable<MazeCell> Route(DungeonLayout layout)
    {
        var queue = new Queue<MazeCell[]>();
        var seen = new HashSet<MazeCell> { layout.StartCell };
        queue.Enqueue([layout.StartCell]);
        while (queue.TryDequeue(out var path))
        {
            if (path[^1] == layout.BossCell) return path;
            foreach (var cell in layout.Cells.Keys.Where(cell => layout.CanTraverse(path[^1], cell) && seen.Add(cell)))
                queue.Enqueue([.. path, cell]);
        }
        throw new InvalidOperationException("The content does not have a route to the boss.");
    }

    private static LearningFixture NewFixture(Clock clock, string? path = null) =>
        new(existing: path, useArchive: true, configure: services =>
        {
            services.AddSingleton(new PvfContentOptions { ArchivePath = ContentArchive.Path });
            services.AddSingleton<TimeProvider>(clock);
        });

    private static void InitializeDrops(IServiceProvider services)
    {
        services.GetRequiredService<IIndependentDropRuleService>().Initialize();
        services.GetRequiredService<IExtraDropRuleService>().Initialize();
        services.GetRequiredService<IMonsterDeclaredDropRuleService>().Initialize();
        services.GetRequiredService<IWorldDropRuleService>().Initialize();
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = Start;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
