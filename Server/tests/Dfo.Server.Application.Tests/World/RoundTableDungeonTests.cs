using System.Buffers.Binary;
using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Tests.Characters;
using Dfo.Server.Application.Characters;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Tests.Inventory;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Channel;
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
using Dfo.Server.Protocol.Game.MonsterDeath;
using Dfo.Server.Protocol.Game.QuestAcceptance;
using Dfo.Server.Protocol.Game.QuestCompletion;
using Dfo.Server.Protocol.Game.QuestProgress;
using Dfo.Server.Protocol.Game.TownProjection;
using Dfo.Server.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.World;

public sealed class RoundTableDungeonTests
{
    private static readonly TownAreaKey Gate = new(1, 103, 1);
    private static readonly DateTimeOffset Start = new(2026, 12, 2, 21, 56, 0, TimeSpan.Zero);

    private sealed class RoundTableQuestFactAttribute : FactAttribute
    {
        public RoundTableQuestFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("DFO_TEST_ROUND_TABLE_QUESTS") != "1")
                Skip = "Set DFO_TEST_ROUND_TABLE_QUESTS=1 and PVF_ARCHIVE_PATH to the --quests candidate archive.";
        }
    }

    [RoundTableQuestFact]
    public async Task Introduction_unlocks_the_summons_and_a_daily_shop_consumes_one_seal()
    {
        using var f = new ShopFixture(services =>
        {
            services.AddSingleton(new RoundTableQuestOptions(true));
            services.AddSingleton<IItemPlacementDefinitionSource, PvfItemPlacementDefinitionSource>();
            services.AddSingleton<INpcShopDefinitionSource, PvfNpcShopDefinitionSource>();
            services.AddSingleton<ICharacterSkillPointDomainService, CharacterSkillPointDomainService>();
        }, useArchive: true);
        var services = f.Services;
        f.Sql($"""
            UPDATE characters SET level=50,exp={f.ExperienceForLevel(50)} WHERE character_id=1;
            INSERT INTO character_condition(character_id,pc_room_state) VALUES(1,0),(2,0);
            INSERT INTO character_pvp_record(character_id) VALUES(1),(2);
            INSERT INTO character_pvp_skill_state(character_id) VALUES(1),(2);
            INSERT INTO character_settings(character_id) VALUES(1),(2);
            INSERT INTO character_expert_job(character_id) VALUES(1),(2);
            """);
        await GrantSeals(3);
        var dispatch = new NetworkDispatchContext(f.Connection);
        var acceptance = services.GetRequiredService<AcceptQuestHandler>();
        var move = services.GetRequiredService<SetUserAreaHandler>();
        var commands = services.GetRequiredService<ICommandBus>();
        var events = services.GetRequiredService<IEventManagementDomainService>();
        var now = f.Clock.GetUtcNow();
        const ushort intro = RoundTableQuestIds.Introduction;
        const ushort tristan = 8571;
        var content = services.GetRequiredService<IQuestDefinitionDomainService>();
        foreach (var summons in RoundTableQuestIds.Summons)
        {
            var definition = Assert.IsType<QuestDefinition>(await content.FindAsync(summons.QuestId, default));
            Assert.Equal(QuestKillParseStatus.Parsed, definition.KillObjectives.Status);
            Assert.Contains(definition.CompletedQuestPrerequisiteGroups, group => group.Contains(intro));
        }
        await Move(2, 0, 580, 205);
        await Accept(intro, false);
        await TestGameplay.RunAsync(services, () => TestUseCase.RunAsync(services, async () =>
        {
            await events.ChangeAsync(new(10001, 0, "configure", "Round Table", "Round Table", "", "", "",
                now.AddHours(-1), now.AddDays(2)), "test", now, default);
            return await events.ChangeAsync(new(10001, 1, "enable"), "test", now, default);
        }));
        await Move(103, 1, 493, 329);
        Assert.Equal((byte)2, StandingTown());
        await Accept(tristan, false);
        await Accept(intro, true);
        await services.GetRequiredService<SetQuestTriggerHandler>().HandleAsync(dispatch,
            new SetQuestTriggerRequest(GameMessageMetadata.Empty, intro, 0, false), default);
        await Finish(intro, true);
        await Move(103, 1, 493, 329);
        Assert.Equal((byte)103, StandingTown());
        Assert.Equal(NpcShopRejection.ShopUnavailable, (await Buy()).Rejection);
        await Accept(tristan, true);
        await Finish(tristan, false);
        await TestGameplay.RunAsync(services, () => TestUseCase.RunAsync(services, async () =>
        {
            var progress = services.GetRequiredService<IQuestProgressDomainService>();
            QuestProgressFact[] defeats =
            [
                new QuestEnemyDefeated(4128, DungeonDifficulty.Normal, 110271, HuntEnemyTargetTypes.Monster),
                .. Enumerable.Repeat<QuestProgressFact>(new QuestEnemyDefeated(4127, DungeonDifficulty.Normal,
                    110271, HuntEnemyTargetTypes.Monster), 4),
            ];
            await progress.ReportAsync(f.Session.AccountId, f.Session.CharacterId, defeats, default);
            return true;
        }));
        await Finish(tristan, false);
        await TestGameplay.RunAsync(services, () => TestUseCase.RunAsync(services, () =>
            services.GetRequiredService<IQuestProgressDomainService>().ReportAsync(f.Session.AccountId,
                f.Session.CharacterId, [new QuestEnemyDefeated(4127, DungeonDifficulty.Normal, 110271,
                    HuntEnemyTargetTypes.Monster)], default)));
        await Finish(tristan, true);
        Assert.Equal(NpcShopRejection.None, (await Buy()).Rejection);
        Assert.Equal(NpcShopRejection.PurchaseLimitReached, (await Buy()).Rejection);
        Assert.Equal(2, f.Count(490002898));
        Assert.Equal(1, f.Count(490003160));
        f.Clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal(NpcShopRejection.None, (await Buy()).Rejection);
        Assert.Equal(1, f.Count(490002898));
        Assert.Equal(2, f.Count(490003160));
        await GrantSeals(999);
        await Move(103, 0, 594, 234);
        Assert.Equal(NpcShopRejection.None, (await Buy(490002905, 1296, 20159)).Rejection);
        await Move(103, 1, 493, 329);
        Assert.Equal(NpcShopRejection.PurchaseLimitReached, (await Buy(490002905, 1295, 20166)).Rejection);
        Assert.Equal(500, f.Count(490002898));

        async Task Move(byte town, byte area, short x, short y) => await move.HandleAsync(dispatch,
            new SetUserAreaRequest(GameMessageMetadata.Empty, town, area, x, y), default);
        Task GrantSeals(int count) => TestGameplay.RunAsync(services, () => TestUseCase.RunAsync(services, () =>
            services.GetRequiredService<IItemDeliveryDomainService>().GrantToInventoryAsync(f.Session.AccountId, f.Session.CharacterId,
                [new(490002898, count)], "Round Table test seals", default, mailOverflow: false, options: ItemDeliveryOptions.FullInventory)));
        byte? StandingTown() => services.GetRequiredService<IOnlineCharacterRuntimeDomainService>().StandingOf(f.Session)?.Area.TownId;
        async Task Accept(ushort quest, bool expected)
        {
            await acceptance.HandleAsync(dispatch, new AcceptQuestRequest(GameMessageMetadata.Empty, quest), default);
            Assert.Equal(expected, f.Sender.Messages.OfType<AcceptQuestAcknowledgement>().Last().Accepted);
        }
        async Task Finish(ushort quest, bool expected)
        {
            byte[] body = [0x22, 0, 0, 0, 0xFF, 0xFF, 1, 0, 0xFF, 0xFF];
            BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(2), quest);
            await EffectRequestTransport.SendRaw(f, new(1, 0x0022, 0, EffectRequestTransport.FreshSequence(f)), body);
            Assert.Equal(expected, f.Sender.Messages.OfType<FinishQuestAcknowledgement>().Last().Finished);
        }
        ValueTask<BuyItemOutcome> Buy(int item = 490003160, int shopId = 101201, int npc = 20161) =>
            commands.SendAsync(new GameBuyItemCommand(dispatch, new BuyItemRequest(GameMessageMetadata.Empty, item, 1, shopId, npc)), default);
    }

    [PvfFact]
    public async Task Public_handlers_enter_the_archive_gate_clear_arena_return_and_spend_the_mailed_seals()
    {
        using var f = new ShopFixture(services =>
        {
            services.AddSingleton<IDungeonExperienceProgressionPolicySource, PvfDungeonExperienceProgressionPolicySource>();
            services.AddSingleton<IItemPlacementDefinitionSource, PvfItemPlacementDefinitionSource>();
            services.AddSingleton<INpcShopDefinitionSource, PvfNpcShopDefinitionSource>();
            services.AddSingleton<ICharacterSkillPointDomainService, CharacterSkillPointDomainService>();
            services.AddSingleton(ChannelEntryOptions.Legacy with { DefaultTownId = 103 });
        }, useArchive: true);
        var services = f.Services;
        InitializeDrops(services);
        f.Sql($"""
            UPDATE characters SET level=50,exp={f.ExperienceForLevel(50)} WHERE character_id=1;
            INSERT INTO character_condition(character_id,pc_room_state) VALUES(1,0),(2,0);
            INSERT INTO character_pvp_record(character_id) VALUES(1),(2);
            INSERT INTO character_pvp_skill_state(character_id) VALUES(1),(2);
            INSERT INTO character_settings(character_id) VALUES(1),(2);
            INSERT INTO character_expert_job(character_id) VALUES(1),(2);
            """);
        await TestGameplay.RunAsync(services, async () =>
        {
            var events = services.GetRequiredService<IEventManagementDomainService>();
            var now = f.Clock.GetUtcNow();
            var scope = services.GetRequiredService<Dfo.Server.Application.Transactions.DomainTransactionScope>();
            await using var tx = scope.Begin();
            await events.ChangeAsync(new(10001, 0, "configure", "圆桌骑士", "圆桌", "", "", "",
                now.AddHours(-1), now.AddHours(1)), "test", now, default);
            await events.ChangeAsync(new(10001, 1, "enable"), "test", now, default);
            await tx.CommitAsync(default);
        });

        var dispatch = new NetworkDispatchContext(f.Connection);
        var atGate = new SetUserAreaRequest(GameMessageMetadata.Empty, 103, 1, 493, 329);
        var towns = services.GetRequiredService<ITownDefinitionSource>();
        var town = (await towns.GetAsync(103, default))!;
        Assert.Equal(0, town.Gate!.AreaId);
        var login = await services.GetRequiredService<IEntryPlacementRuleService>()
            .ResolveAsync(new(1, f.Connection.ListenerPort, ChannelEntryKind.General), 0, default);
        Assert.Equal(((byte)103, (byte)0, (short)594, (short)234),
            (login.Spawn.TownId, login.Spawn.AreaId, login.Spawn.X, login.Spawn.Y));
        var gate = town.AreaAt(1)!;
        Assert.Equal(107, gate.Operand1);
        Assert.Contains(20166, await towns.GetNpcIdsAsync(gate.MapPath, default));
        var moveTown = services.GetRequiredService<SetUserAreaHandler>();
        await moveTown.HandleAsync(dispatch, new SetUserAreaRequest(GameMessageMetadata.Empty, 103, 0, 594, 234), default);
        Assert.Equal((byte)103, services.GetRequiredService<IOnlineCharacterRuntimeDomainService>().StandingOf(f.Session)?.Area.TownId);
        await moveTown.HandleAsync(dispatch, atGate, default);
        Assert.Equal((byte)1, services.GetRequiredService<IOnlineCharacterRuntimeDomainService>().StandingOf(f.Session)?.Area.AreaId);
        await services.GetRequiredService<EnterSelectDungeonHandler>().HandleAsync(dispatch,
            new EnterSelectDungeonRequest(GameMessageMetadata.Empty, 0), default);
        await services.GetRequiredService<EnterSelectDungeonHandler>().HandleAsync(dispatch,
            new EnterSelectDungeonRequest(GameMessageMetadata.Empty, 0), default);
        Assert.Equal((byte)1, services.GetRequiredService<IDungeonEntryIntentDomainService>().Find(f.Session)?.SelectionOrigin?.AreaId);
        await QueryProgress();
        Assert.Equal(new byte[] { 106, 0, 0, 0, 0, 0, 0, 0, 0 }, LastProgress());
        await QueryProgress(109);
        Assert.Equal(new byte[] { 109, 0, 0, 0, 0, 0, 0, 0, 0 }, LastProgress());
        var select = services.GetRequiredService<SelectDungeonHandler>();
        var runs = services.DungeonRuns();
        await select.HandleAsync(dispatch, new SelectDungeonRequest(GameMessageMetadata.Empty, 4128, 0, 0, 0), default);
        Assert.Null(runs.Find(f.Session.CharacterId));
        await select.HandleAsync(dispatch, new SelectDungeonRequest(GameMessageMetadata.Empty, 4127, 0, 0, 0), default);
        var started = Assert.IsType<DungeonRunState>(runs.Find(f.Session.CharacterId));
        Assert.Equal(4127, started.Layout.DungeonId);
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
        Assert.Equal(8, (await services.GetRequiredService<ICharacterFatigueDomainService>()
            .BalanceOfAsync(f.Session.CharacterId, default)).Used);
        Assert.Equal(2, f.Scalar("SELECT SUM(item_count) FROM mailbox_attachments WHERE item_template_id=490002898"));
        await services.GetRequiredService<SetPlayResultHandler>().HandleAsync(dispatch,
            new SetPlayResultRequest(GameMessageMetadata.Empty, 80), default);
        Assert.True(runs.Find(f.Session.CharacterId)!.IsSettled);
        await services.GetRequiredService<EplpCommandHandler>().HandleAsync(dispatch,
            new EplpCommandRequest(GameMessageMetadata.Empty, 1, 2), default);
        Assert.Null(runs.Find(f.Session.CharacterId));
        await QueryProgress();
        Assert.Equal(new byte[] { 106, 0, 0, 0, 1, 0, 0, 0, 0 }, LastProgress());
        var attachment = f.Scalar("SELECT attachment_id FROM mailbox_attachments WHERE item_template_id=490002898");
        await services.GetRequiredService<MailboxClaimHandler>().HandleAsync(dispatch,
            new MailboxClaimRequest(GameMessageMetadata.Empty, MailboxIds.Attachment(attachment)), default);
        Assert.Equal(0, f.Sender.Messages.OfType<MailboxClaimResponse>().Last().Error);
        Assert.Equal(1, f.Scalar($"SELECT claimed_flag FROM mailbox_attachments WHERE attachment_id={attachment}"));
        await services.GetRequiredService<BuyItemHandler>().HandleAsync(dispatch,
            new BuyItemRequest(GameMessageMetadata.Empty, 490002900, 1, 1295, 20166), default);
        Assert.Equal(0, f.Sender.Messages.OfType<BuyItemResponse>().Last().ErrorCode);
        Assert.Equal(1, f.Count(490002900));
        Assert.Equal(1, f.Count(490002898));

        ValueTask QueryProgress(byte sequenceKey = 106) => EffectRequestTransport.SendRaw(f,
            new(1, 0x035D, 0, EffectRequestTransport.FreshSequence(f)), [sequenceKey, 0, 0, 0]);

        byte[] LastProgress() => f.Sender.Outbound.Frames.Last(frame =>
            frame[0] == 0 && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == 0x025B)[15..];
    }

    [PvfTheory]
    [InlineData(false, false, 4127, 4128, 110271, 110269, 2)]
    [InlineData(true, false, 4124, 4125, 110272, 110270, 4)]
    [InlineData(true, true, 4124, 4125, 110272, 110270, 4)]
    public async Task Real_content_runs_both_routes_and_pays_each_completed_stage_once(
        bool guildMode, bool allowSolo, int rescue, int castle, int rescueBoss, int castleBoss, int seals)
    {
        var clock = new Clock();
        await using var fixture = NewFixture(clock, allowSolo: allowSolo);
        await fixture.SeedAsync();
        InitializeDrops(fixture.Services);
        var players = guildMode && !allowSolo ? new[] { fixture.Session, fixture.EnterWorld(2, 72, "round-table-peer") }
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
                await activity.ChangeAsync(new(10001, 0, "configure", "圆桌骑士", "圆桌", "", "", "",
                    clock.Now.AddDays(-1), clock.Now.AddDays(1)), "test", clock.Now, default);
                await activity.ChangeAsync(new(10001, 1, "enable"), "test", clock.Now, default);
                await tx.CommitAsync(default);
            }
        });

        if (guildMode && !allowSolo)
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
            Assert.Equal(DungeonEntryFailure.MissingPrerequisite,
                (await Enter(context with { Participants = [participants[0]] })).Failure);
            Assert.Equal((byte)1, (await Enter(context)).BlockedSlot);
            fixture.Sql("UPDATE guild_members SET guild_id=1,is_leader=0 WHERE character_id=72");
        }

        Assert.Equal(DungeonEntryFailure.MissingPrerequisite, (await Enter(context with
        {
            Facts = context.Facts with { Intent = DungeonEntryIntent.Interactive with { SelectionOrigin = new TownAreaKey(1, 2, 2) } },
        })).Failure);
        Assert.Equal(DungeonEntryFailure.MissingOrdinaryMapOpening, (await Enter(context with { DungeonId = castle })).Failure);
        Assert.Equal(DungeonEntryFailure.MissingPrerequisite, (await Enter(context with { DungeonId = 4113 })).Failure);
        Assert.Null(await quota.ReadAsync(leader, UsageQuotaKey.RoundTable(castle, day), default));
        var level = checked((byte)fixture.Scalar($"SELECT level FROM characters WHERE character_id={leader.Value}"));
        var scale = services.GetRequiredService<IExperienceRuleService>().CharacterScale();
        fixture.Sql($"UPDATE characters SET level=49,exp={scale.ExperienceForLevel(49)} WHERE character_id={leader.Value}");
        Assert.Equal(DungeonEntryFailure.LevelTooLow, (await Enter(context)).Failure);
        fixture.Sql($"UPDATE characters SET level={level},exp={scale.ExperienceForLevel(level)} WHERE character_id={leader.Value}");
        var fatigue = services.GetRequiredService<ICharacterFatigueDomainService>();
        var allowance = await fatigue.BalanceAtAsync(leader, clock.Now, default);
        fixture.Sql($"INSERT INTO character_fatigue VALUES ({leader.Value},{allowance.Total - 7},0,{clock.Now.ToUnixTimeMilliseconds()})");
        Assert.Equal(7, (await fatigue.BalanceAtAsync(leader, clock.Now, default)).Remaining);
        Assert.Equal(DungeonEntryFailure.InsufficientFatigue, (await Enter(context)).Failure);
        Assert.Null(await quota.ReadAsync(leader, UsageQuotaKey.RoundTable(rescue, day), default));
        fixture.Sql($"DELETE FROM character_fatigue WHERE character_id={leader.Value}");
        await Clear(rescue, rescueBoss, injectRewardFailure: guildMode && !allowSolo);
        Assert.Equal(DungeonEntryFailure.AlreadyInDungeon, (await Enter(context)).Failure);
        await Exit();
        if (guildMode)
            Assert.Equal(DungeonEntryFailure.MissingOrdinaryMapOpening, (await Enter(context with { DungeonId = 4126 })).Failure);
        await Clear(castle, castleBoss);
        await Exit();
        if (guildMode)
        {
            await Clear(4126, 110282);
            await Exit();
        }
        var totalSeals = 2 * seals + (guildMode ? 6 : 0);

        foreach (var player in players)
        {
            Assert.Equal(totalSeals, SealCount(player.CharacterId));
            foreach (var dungeon in new[] { rescue, castle })
                Assert.Equal(1, (await quota.ReadAsync(player.CharacterId, UsageQuotaKey.RoundTable(dungeon, day), default))?.UsedCount);
            Assert.Equal(guildMode ? 24 : 16, (await services.GetRequiredService<ICharacterFatigueDomainService>()
                .BalanceOfAsync(player.CharacterId, default)).Used);
        }

        Assert.Equal(DungeonEntryFailure.DailyEntryLimitReached, (await Enter(context)).Failure);
        Assert.Equal(totalSeals, SealCount(leader));

        await using var reopened = NewFixture(clock, fixture.Path);
        var activityDungeon = reopened.Services.GetRequiredService<IRoundTableDungeonDomainService>();
        var persisted = Assert.IsType<RoundTableDungeonState>(await activityDungeon.ReadStateAsync(leader, clock.Now, default));
        Assert.Equal(0, Assert.Single(persisted.Entries, row => row.DungeonId == rescue).Remaining);
        Assert.Equal(guildMode ? 3 : 0, persisted.GuildProgress);
        Assert.Equal(guildMode ? 0 : 2, persisted.NormalProgress);
        clock.Now = clock.Now.AddMinutes(10);
        Assert.NotEqual(day, reset.PeriodDay(clock.Now));
        var nextDay = Assert.IsType<RoundTableDungeonState>(await activityDungeon.ReadStateAsync(leader, clock.Now, default));
        Assert.All(nextDay.Entries, row => Assert.Equal(1, row.Remaining));
        Assert.Equal(0, nextDay.NormalProgress);
        Assert.Equal(0, nextDay.GuildProgress);
        Assert.Equal(DungeonEntryFailure.MissingOrdinaryMapOpening, (await Enter(context with { DungeonId = castle })).Failure);
        Assert.NotNull((await Enter(context)).Entry);
        await Exit();
        Assert.Equal(DungeonEntryFailure.DailyEntryLimitReached, (await Enter(context)).Failure);
        Assert.Equal(totalSeals, SealCount(leader));

        ValueTask<DungeonEntryAttempt> Enter(DungeonEntryContext entry) => DungeonEntryRouteDriver.EnterAsync(services, entry);

        Task Exit() => TestGameplay.RunAsync(services, async () =>
        {
            await using var tx = fixture.Scope.Begin();
            var leaving = await services.GetRequiredService<IDungeonRunDepartureDomainService>()
                .EndRunAsync(runs.Find(leader)!.RunId);
            Assert.Equal(players.Length, leaving.Count);
            await tx.CommitAsync(default);
        });

        int SealCount(CharacterId player) => fixture.Scalar($"""
            SELECT COALESCE(SUM(a.item_count),0) FROM mailbox_attachments a
            JOIN mailbox_messages m USING(message_id)
            WHERE m.receiver_character_id={player.Value} AND a.item_template_id=490002898
            """);

        Task Clear(int dungeon, int expectedBoss, bool injectRewardFailure = false) => TestGameplay.RunAsync(services, async () =>
        {
            var entry = await Enter(context with { DungeonId = dungeon });
            Assert.True(entry.Entry is not null, $"{entry.Failure}: {entry.Detail}");
            Assert.Equal(DungeonRunKind.RoundTable, entry.Entry.Layout.Mode.Kind);
            var layout = entry.Entry.Layout;
            var path = dungeon == 4126
                ? new MazeCell[] { layout.StartCell, new(1, 1), new(0, 1), new(1, 1), new(2, 1), new(1, 1), layout.BossCell }
                : Route(layout);
            var gateRefusals = 0;
            foreach (var cell in path)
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
                var actors = current.CurrentCellState.Actors.Where(actor => actor.BlocksClear && !actor.IsDead)
                    .OrderBy(actor => actor.Actor.IsBoss).ToArray();
                if (current.IsBossRoom)
                {
                    Assert.Contains(actors, actor => actor.Actor.Code == expectedBoss && actor.Actor.Level == 85);
                    Assert.DoesNotContain(actors.SelectMany(actor => actor.PendingLoot), loot => loot.ItemId == 490002898);
                }
                foreach (var actor in actors)
                {
                    var request = new MonsterDeathSettlementRequest(players[0], players, current.RunId, current.RoomVersion, actor.Sequence);
                    var final = current.IsBossRoom && actor == actors[^1];
                    if (final && injectRewardFailure)
                    {
                        fixture.Sql("""
                            CREATE TRIGGER fail_round_table_mail BEFORE INSERT ON mailbox_messages
                            WHEN NEW.receiver_character_id=72 BEGIN SELECT RAISE(ABORT,'test mail failure'); END
                            """);
                        var failure = await Assert.ThrowsAsync<SqliteException>(() => Settle(request, players.Length));
                        Assert.Contains("test mail failure", failure.Message);
                        Assert.All(players, player => Assert.Equal(0, SealCount(player.CharacterId)));
                        Assert.Null(await quota.ReadAsync(leader, UsageQuotaKey.RoundTableClear(dungeon, day), default));
                        fixture.Sql("DROP TRIGGER fail_round_table_mail");
                    }
                    await Settle(request, players.Length);
                    if (final) await Settle(request, 0);
                }
                if (!current.IsBossRoom)
                    Assert.False(runs.Find(leader)!.ClearOpen);
                if (dungeon == 4126 && cell == new MazeCell(1, 1) && gateRefusals < 2)
                {
                    gateRefusals++;
                    await using var attempt = fixture.Scope.Begin();
                    var denied = await visit.TryMoveAsync(leader, current, layout.BossCell, default);
                    Assert.Null(denied.Visit);
                    Assert.Equal(cell, runs.Find(leader)!.CurrentCell);
                }
            }
            if (dungeon == 4126) Assert.Equal(2, gateRefusals);
            var cleared = runs.Find(leader)!;
            var clear = services.GetRequiredService<IDungeonClearDomainService>();
            Assert.NotNull(await clear.TryOpenClearAsync(players[0].AccountId, leader, cleared.RunId, cleared.RoomVersion, default));
            Assert.True(runs.Find(leader)!.ClearOpen);
        });

        async Task Settle(MonsterDeathSettlementRequest request, int expected)
        {
            await using var tx = fixture.Scope.Begin();
            var room = runs.Find(leader)!;
            var actor = room.CurrentCellState.Actors.Single(a => a.Sequence == request.Actor);
            var result = await TestEffectFootprints.Run(players, cap => deaths.SettleAsync(request, cap, default));
            Assert.True(expected == result.Participants.Count,
                $"room {room.CurrentRoomMapId}, actor {actor.Actor.Code}, sequence {actor.Sequence}, type {actor.Actor.ActorType}: expected {expected}, got {result.Participants.Count}");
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

    private static LearningFixture NewFixture(Clock clock, string? path = null, bool allowSolo = false) =>
        new(existing: path, useArchive: true, configure: services =>
        {
            services.AddSingleton(new PvfContentOptions { ArchivePath = ContentArchive.Path });
            services.AddSingleton<TimeProvider>(clock);
            services.AddSingleton(new RoundTableAdmissionOptions(allowSolo));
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
