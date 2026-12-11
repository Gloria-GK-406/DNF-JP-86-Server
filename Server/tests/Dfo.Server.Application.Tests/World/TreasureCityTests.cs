using Dfo.Server.Application.Events;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.Tests.Characters;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.World;

/// <summary>Runs the activity against the registered rooms, shops and rewards in the actual PVF.</summary>
public sealed class TreasureCityTests
{
    private const int DungeonId = 4107;
    private const int TicketId = 10004698;
    private const int RewardId = 10004697;
    private static readonly CharacterId Character = new(71);
    private static readonly DungeonRunParticipant Player = new(new(1), Character, 0, true);
    private static readonly DungeonEntryContext Entry = new(DungeonId,
        DungeonEntryFacts.None with { Difficulty = DungeonDifficulty.Adventure }, 0, 0, [Player]);

    [SkippableFact]
    public async Task First_selection_refill_tops_up_once_and_uses_the_game_day()
    {
        await TestGameplay.RunAsync(async () =>
        {
            await using var fixture = await CreateFixtureAsync();
            var beforeReset = new DateTimeOffset(2026, 12, 3, 5, 59, 0, TimeSpan.FromHours(8));
            var configuration = fixture.Services.GetRequiredService<IDailyRefillConfigurationDomainService>();
            var refill = fixture.Services.GetRequiredService<IDailyRefillDomainService>();
            var rule = Assert.Single(await configuration.EffectiveAsync(beforeReset, default), x => x.ItemId == TicketId);
            Assert.Equal(1, rule.Quantity);
            Assert.Equal(DailyRefillMode.RefillToTarget, rule.Mode);

            async Task<int> GrantAsync(DateTimeOffset at)
            {
                await using var tx = fixture.Scope.Begin();
                var result = await refill.ApplyDailyRefillAsync(Player.AccountId, Character, [rule], at, default);
                await tx.CommitAsync(default);
                return result.Grants.Sum(x => x.GrantedCount);
            }

            Assert.Equal(1, await GrantAsync(beforeReset));
            Assert.Equal(1, await TicketCountAsync(fixture));
            await using (var tx = fixture.Scope.Begin())
            {
                var ticketContainer = fixture.Services.GetRequiredService<ICharacterBusinessInventoryDomainService>()
                    .GetStore(Character, BusinessInventoryStoreKind.Item).GetContainer(rule.Destination.Space, isDefault: true);
                var ticket = Assert.Single(await ticketContainer.GetAllAsync(default), x => x.ItemId == TicketId);
                var lifecycle = fixture.Services.GetRequiredService<IItemLifecycleDomainService>();
                await lifecycle.DeleteItemAsync(await ticketContainer.TakeAsync(ticket, 1, default), default);
                await tx.CommitAsync(default);
            }

            Assert.Equal(0, await GrantAsync(beforeReset));
            Assert.Equal(0, await TicketCountAsync(fixture));
            Assert.Equal(1, await GrantAsync(beforeReset.AddMinutes(1)));
            Assert.Equal(1, await TicketCountAsync(fixture));
            Assert.Equal(0, await GrantAsync(beforeReset.AddDays(1)));
            Assert.Equal(1, await TicketCountAsync(fixture));
        });
    }

    [SkippableFact]
    public async Task Shared_entry_checks_eligibility_and_debits_only_when_committed()
    {
        await TestGameplay.RunAsync(async () =>
        {
            await using var fixture = await CreateFixtureAsync();
            var routes = fixture.Services.GetRequiredService<IDungeonEntryRoutingDomainService>();
            var grants = fixture.Services.GetRequiredService<IItemGrantDomainService>();
            var runs = fixture.Services.DungeonRuns();
            TestParties.EnsureEntryParty(runs, [Player]);

            async Task<DungeonEntryAttempt> EnterAsync(DungeonEntryContext entry, bool commit = true)
            {
                await using var tx = fixture.Scope.Begin();
                var result = await routes.EnterAsync(entry, default);
                if (commit) await tx.CommitAsync(default);
                return result;
            }

            var wrongGate = await EnterAsync(Entry);
            Assert.True(wrongGate.Failure == DungeonEntryFailure.MissingPrerequisite, $"{wrongGate.Failure}: {wrongGate.Detail}");
            StandAtGate(fixture);
            Assert.Equal(DungeonEntryFailure.MissingRequiredItem, (await EnterAsync(Entry)).Failure);
            await using (var tx = fixture.Scope.Begin())
            {
                await grants.GrantAllPersistentAsync(Character, TicketId, 2, default);
                await tx.CommitAsync(default);
            }
            var character = fixture.Services.GetRequiredService<ICharacterDomainService>().Get(Character);
            async Task SetLevelAsync(byte level)
            {
                await using var tx = fixture.Scope.Begin();
                await character.SetLevelAsync(level, default);
                await tx.CommitAsync(default);
            }

            await SetLevelAsync(26);
            Assert.Equal(DungeonEntryFailure.LevelTooLow, (await EnterAsync(Entry)).Failure);
            await SetLevelAsync(27);
            Assert.Equal(DungeonEntryFailure.MissingPrerequisite,
                (await EnterAsync(Entry with { PracticeMode = 1 })).Failure);
            Assert.Equal(DungeonEntryFailure.MissingPrerequisite,
                (await EnterAsync(Entry with { Participants = [Player, new(new(2), new(72), 1, false)] })).Failure);
            Assert.Equal(DungeonEntryFailure.DifficultyNotUnlocked,
                (await EnterAsync(Entry with { Facts = Entry.Facts with { Difficulty = DungeonDifficulty.Normal } })).Failure);
            Assert.Equal(2, await TicketCountAsync(fixture));

            var trial = await EnterAsync(Entry, commit: false);
            Assert.True(trial.Entry is not null, $"{trial.Failure}: {trial.Detail}");
            Assert.Null(runs.Find(Character));
            Assert.Equal(2, await TicketCountAsync(fixture));

            var accepted = await EnterAsync(Entry);
            Assert.Equal(DungeonRunKind.TreasureCity, accepted.Entry!.Layout.Mode.Kind);
            Assert.Single(accepted.Entry.InventoryChanges);
            Assert.NotNull(runs.Find(Character));
            Assert.Equal(1, await TicketCountAsync(fixture));
            Assert.Equal(0, (await fixture.Services.GetRequiredService<ICharacterFatigueDomainService>()
                .BalanceOfAsync(Character, default)).Used);
            Assert.Equal(DungeonEntryFailure.AlreadyInDungeon, (await EnterAsync(Entry)).Failure);
            Assert.Equal(1, await TicketCountAsync(fixture));
        });
    }

    private static void StandAtGate(LearningFixture fixture)
    {
        fixture.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>().Begin(
            fixture.Session, new(1, 2, 11), new CharacterPositionState(2, 11, 0, 0, 0), true, 100);
    }

    [SkippableTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Calendar_and_exchange_follow_the_same_switch_for_both_placement_sources(bool staticPlacement)
    {
        await TestGameplay.RunAsync(async () =>
        {
            const int exchangeNpc = 20061;
            const int exchangeShop = 1231;
            await using var f = await CreateFixtureAsync(staticPlacement ? services =>
                services.AddSingleton<ITownDefinitionSource>(sp => ProtocolAlgorithmFixture.Decorate<ITownDefinitionSource>(
                    ActivatorUtilities.CreateInstance<PvfTownDefinitionSource>(sp), (method, args) =>
                        method.Name == nameof(ITownDefinitionSource.GetNpcIdsAsync)
                            && args[0] is string path && path.EndsWith("/Underfoot_Event.map", StringComparison.OrdinalIgnoreCase)
                            ? (true, ValueTask.FromResult<IReadOnlyList<int>>([exchangeNpc])) : (false, null))) : null,
                open: false);
            var now = new DateTimeOffset(2026, 12, 3, 12, 0, 0, TimeSpan.FromHours(8));
            var visibility = f.Services.GetRequiredService<IActivityTownNpcDomainService>();
            var management = f.Services.GetRequiredService<IEventManagementDomainService>();
            var shop = f.Services.GetRequiredService<INpcShopDomainService>();
            var runtime = f.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>();
            const int product = 10004687;
            const int bags = 14;
            var eventId = TreasureCityEvent.Definition.EventId;
            runtime.Begin(f.Session, new(1, 2, 2), new(2, 2, 560, 265, 0), true, 100);

            async Task<NpcShopPurchaseResult> BuyAsync(int npcId = exchangeNpc, int shopId = exchangeShop)
            {
                await using var tx = f.Scope.Begin();
                var purchase = await TestEffectFootprints.Run(f.Session, effects => shop.PurchaseAsync(
                    f.Session, product, 1, shopId, npcId, now, effects, default));
                await tx.CommitAsync(default);
                return purchase;
            }

            async Task CheckProjectionAsync(bool visible)
            {
                var displays = await visibility.ReadDisplaysAsync(2, 2, eventId, now, default);
                if (staticPlacement)
                    Assert.Empty(displays);
                else
                    Assert.Equal(visible, Assert.Single(displays, display => display.Placement.Position.NpcId == exchangeNpc).Visible);
            }

            await CheckProjectionAsync(false);
            Assert.DoesNotContain(await management.GetEventInfoListAsync(Player.AccountId, now, default), info => info.EventId == eventId);
            Assert.Equal(NpcShopRejection.ShopUnavailable, (await BuyAsync()).Rejection);
            Assert.Equal(NpcShopRejection.ShopUnavailable, (await shop.PurchaseCountsAsync(f.Session, exchangeNpc, now, default)).Rejection);
            await using (var tx = f.Scope.Begin())
            {
                await EnableAsync(management, now);
                await f.Services.GetRequiredService<IItemGrantDomainService>()
                    .GrantAllPersistentAsync(Character, RewardId, bags, default);
                await tx.CommitAsync(default);
            }
            await CheckProjectionAsync(true);
            var row = Assert.Single(await management.GetEventInfoListAsync(Player.AccountId, now, default), info => info.EventId == eventId);
            Assert.True(row.HasDetail);
            Assert.Equal("壕罐的财宝之城", row.Title);
            Assert.Contains("暗黑城山麓", row.Description);
            Assert.DoesNotContain(await management.GetEventInfoListAsync(Player.AccountId, row.EndsAt, default), info => info.EventId == eventId);
            Assert.Empty(await visibility.ReadDisplaysAsync(2, 11, eventId, now, default));
            Assert.Empty(await visibility.ReadDisplaysAsync(2, 2, eventId + 1, now, default));
            Assert.Equal(NpcShopRejection.ShopUnavailable, (await BuyAsync(npcId: 1)).Rejection);
            Assert.Equal(NpcShopRejection.ShopUnavailable, (await BuyAsync(shopId: 1)).Rejection);
            Assert.Equal(NpcShopRejection.None, (await shop.PurchaseCountsAsync(f.Session, exchangeNpc, now, default)).Rejection);
            Assert.NotNull((await BuyAsync()).Receipt);
            Assert.Equal(0, await CountAsync(f, RewardId));
            Assert.Equal(1, await CountAsync(f, product));
            Assert.Equal(NpcShopRejection.InsufficientMaterials, (await BuyAsync()).Rejection);

            await using (var tx = f.Scope.Begin())
            {
                await management.ChangeAsync(new(eventId, 2, "disable"), "test", now, default);
                await tx.CommitAsync(default);
            }
            await CheckProjectionAsync(false);
            Assert.DoesNotContain(await management.GetEventInfoListAsync(Player.AccountId, now, default), info => info.EventId == eventId);
            Assert.Equal(NpcShopRejection.ShopUnavailable, (await BuyAsync()).Rejection);
        });
    }

    [SkippableFact]
    public async Task A_real_run_loads_each_room_trades_and_awards_one_bag_before_return()
    {
        await TestGameplay.RunAsync(async () =>
        {
            await using var f = await CreateFixtureAsync();
            StandAtGate(f);
            f.Sql("INSERT INTO character_stats(character_id,carried_gold) VALUES(71,1000000)");
            var routes = f.Services.GetRequiredService<IDungeonEntryRoutingDomainService>();
            var visits = f.Services.GetRequiredService<IDungeonVisitDomainService>();
            var deaths = f.Services.GetRequiredService<IMonsterDeathDomainService>();
            var shop = f.Services.GetRequiredService<INpcShopDomainService>();
            var character = f.Services.GetRequiredService<ICharacterDomainService>().Get(Character);
            var runs = f.Services.DungeonRuns();
            TestParties.EnsureEntryParty(runs, [Player]);

            await using (var tx = f.Scope.Begin())
            {
                await f.Services.GetRequiredService<IItemGrantDomainService>()
                    .GrantAllPersistentAsync(Character, TicketId, 1, default);
                var entered = await routes.EnterAsync(Entry, default);
                Assert.True(entered.Entry is not null, $"{entered.Failure}: {entered.Detail}");
                await tx.CommitAsync(default);
            }
            var runtime = f.Services.GetRequiredService<IOnlineCharacterRuntimeDomainService>();
            Assert.NotNull(runtime.LeaveTown(f.Session, TownAreaDepartureReason.DungeonEntry));
            var exitPosition = runtime.PositionOf(f.Session)!;
            var mode = Assert.IsType<DungeonRunMode.TreasureCity>(runs.Find(Character)!.Layout.Mode);
            Assert.Equal(5, mode.Merchants.Count);
            Assert.Equal(0, await TicketCountAsync(f));

            async Task<NpcShopPurchaseResult> BuyAsync(TreasureCityMerchant merchant, bool commit = true)
            {
                await using var tx = f.Scope.Begin();
                var result = await TestEffectFootprints.Run(f.Session, effects => shop.PurchaseAsync(
                    f.Session, 10004694, 1, merchant.ShopId, merchant.NpcId, DateTimeOffset.UtcNow, effects, default));
                if (commit) await tx.CommitAsync(default);
                return result;
            }

            Assert.Equal(NpcShopRejection.ShopUnavailable, (await BuyAsync(mode.Merchants.Values.First())).Rejection);
            MonsterDeathSettlementRequest? lastBossDeath = null;
            var shopped = false;
            while (true)
            {
                var run = runs.Find(Character)!;
                Assert.NotNull(runs.TryMarkParticipantReady(Character, run.RunId, run.RoomVersion));
                if (mode.Merchants.TryGetValue(run.CurrentRoomMapId, out var merchant))
                {
                    var before = await CountAsync(f, 10004694);
                    var gold = await character.GoldAsync(default);
                    var wrongShop = mode.Merchants.Values.First(option => option.ShopId != merchant.ShopId);
                    Assert.Equal(NpcShopRejection.ShopUnavailable, (await BuyAsync(wrongShop)).Rejection);
                    Assert.NotNull((await BuyAsync(merchant, commit: false)).Receipt);
                    Assert.Equal(before, await CountAsync(f, 10004694));
                    Assert.Equal(gold, await character.GoldAsync(default));
                    var purchase = (await BuyAsync(merchant)).Receipt;
                    Assert.NotNull(purchase);
                    Assert.InRange(purchase.Gold, 0, gold - 1);
                    Assert.Equal(before + 1, await CountAsync(f, 10004694));
                    Assert.Equal(NpcShopRejection.PurchaseLimitReached, (await BuyAsync(merchant)).Rejection);
                    Assert.Equal(purchase.Gold, await character.GoldAsync(default));
                    shopped = true;
                }
                while (runs.Find(Character)!.CurrentCellState.Actors.FirstOrDefault(x => x.BlocksClear && !x.IsDead) is { } actor)
                {
                    var request = new MonsterDeathSettlementRequest(f.Session, [f.Session], run.RunId,
                        run.RoomVersion, actor.Sequence);
                    if (run.IsBossRoom)
                    {
                        lastBossDeath = request;
                        await using (var abandoned = f.Scope.Begin())
                            Assert.Single((await TestEffectFootprints.Run(f.Session,
                                effects => deaths.SettleAsync(request, effects, default))).Participants);
                        Assert.Equal(0, await CountAsync(f, RewardId));
                    }
                    await using var tx = f.Scope.Begin();
                    var result = await TestEffectFootprints.Run(f.Session,
                        effects => deaths.SettleAsync(request, effects, default));
                    Assert.True(result.Participants.Count == 1,
                        $"Death refused in map {run.CurrentRoomMapId}, actor {actor.Actor.Code} sequence {actor.Sequence}.");
                    await tx.CommitAsync(default);
                }
                if (run.IsBossRoom) break;
                var next = Assert.Single(run.Layout.Cells.Keys, cell =>
                    !run.VisitedCells.Contains(cell) && run.Layout.CanTraverse(run.CurrentCell, cell));
                await using var movement = f.Scope.Begin();
                var moved = await visits.TryMoveAsync(Character, runs.Find(Character)!, next, default);
                Assert.True(moved.Visit is not null, $"Move from {run.CurrentCell} to {next}: {moved.Failure}");
                await movement.CommitAsync(default);
            }

            Assert.True(shopped);
            Assert.NotNull(lastBossDeath);
            Assert.Equal(1, await CountAsync(f, RewardId));
            await using (var tx = f.Scope.Begin())
            {
                Assert.Empty((await TestEffectFootprints.Run(f.Session,
                    effects => deaths.SettleAsync(lastBossDeath, effects, default))).Participants);
                await tx.CommitAsync(default);
            }
            var completed = runs.Find(Character)!;
            Assert.True(completed.IsCleared);
            Assert.NotNull(await f.Services.GetRequiredService<IDungeonClearDomainService>()
                .TryOpenClearAsync(Player.AccountId, Character, completed.RunId, completed.RoomVersion, default));
            var settlements = f.Services.GetRequiredService<IDungeonClearSettlementDomainService>();
            var settlement = await settlements.BeginAsync(f.Session, runs.Find(Character)!, default);
            Assert.Equal(ClearSettlementStartKind.Claimed, settlement.Kind);
            await using (var tx = f.Scope.Begin())
            {
                await TestEffectFootprints.Run(f.Session, effects => settlements.GrantAsync(Player.AccountId,
                    Character, DungeonId, new(completed.Layout.BasisLevel, completed.Difficulty,
                        completed.Layout.ExperienceWeight, 0), f.Session, completed.RunId.Value,
                    settlement.Attempt!.SettlementLevel, completed.ClearedAt, effects, default));
                await tx.CommitAsync(default);
            }
            settlements.Finish(settlement.Attempt!);
            var exits = f.Services.GetRequiredService<IDungeonExitDomainService>();
            await using (var tx = f.Scope.Begin())
            {
                Assert.Equal([Character], await exits.EndWholeRunAsync(completed.RunId, default));
                await tx.CommitAsync(default);
            }
            Assert.NotNull(runtime.ReturnToTown(f.Session, new(1, exitPosition.TownId, exitPosition.AreaId), exitPosition, true));
            Assert.Null(runs.Find(Character));
            Assert.Equal(1, await CountAsync(f, RewardId));
            Assert.Equal(NpcShopRejection.ShopUnavailable, (await BuyAsync(mode.Merchants.Values.First())).Rejection);
        });
    }

    [SkippableFact]
    public async Task Closing_the_candidate_keeps_existing_tickets()
    {
        await TestGameplay.RunAsync(async () =>
        {
            await using var f = await CreateFixtureAsync();
            StandAtGate(f);
            await using (var tx = f.Scope.Begin())
            {
                var management = f.Services.GetRequiredService<IEventManagementDomainService>();
                await management.ChangeAsync(new(TreasureCityEvent.Definition.EventId, 2, "disable"),
                    "test", f.Services.GetRequiredService<TimeProvider>().GetUtcNow(), default);
                await f.Services.GetRequiredService<IItemGrantDomainService>()
                    .GrantAllPersistentAsync(Character, TicketId, 1, default);
                var refused = await f.Services.GetRequiredService<IDungeonEntryRoutingDomainService>().EnterAsync(Entry, default);
                Assert.Equal(DungeonEntryFailure.OutsideOpeningHours, refused.Failure);
                await tx.CommitAsync(default);
            }
            Assert.Equal(1, await TicketCountAsync(f));
            Assert.Null(f.Services.DungeonRuns().Find(Character));
        });
    }

    [SkippableFact]
    public async Task Admission_quota_is_independent_of_ticket_count_and_resets_at_six()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var clock = new TreasureClock();
            await using var f = await CreateFixtureAsync(s => s.AddSingleton<TimeProvider>(clock));
            StandAtGate(f);
            var routing = f.Services.GetRequiredService<IDungeonEntryRoutingDomainService>();
            var quotas = f.Services.GetRequiredService<IUsageQuotaDomainService>();
            var exits = f.Services.GetRequiredService<IDungeonExitDomainService>();
            var runs = f.Services.DungeonRuns();
            TestParties.EnsureEntryParty(runs, [Player]);
            await using (var tx = f.Scope.Begin())
            {
                await f.Services.GetRequiredService<IItemGrantDomainService>()
                    .GrantAllPersistentAsync(Character, TicketId, 6, default);
                await tx.CommitAsync(default);
            }
            for (var index = 0; index < 4; index++)
            {
                await using (var tx = f.Scope.Begin())
                {
                    var entered = await routing.EnterAsync(Entry, default);
                    Assert.True(entered.Entry is not null, $"{entered.Failure}: {entered.Detail}");
                    await tx.CommitAsync(default);
                }
                await using var departure = f.Scope.Begin();
                await exits.EndWholeRunAsync(runs.Find(Character)!.RunId, default);
                await departure.CommitAsync(default);
            }
            await using (var tx = f.Scope.Begin())
            {
                Assert.Equal(DungeonEntryFailure.DailyEntryLimitReached, (await routing.EnterAsync(Entry, default)).Failure);
                await tx.CommitAsync(default);
            }
            Assert.Equal(2, await TicketCountAsync(f));
            Assert.Equal(4, (await quotas.ReadAsync(Character, UsageQuotaKey.TreasureCity("entries", new(2026, 12, 2)), default))?.UsedCount);
            clock.Now = clock.Now.AddMinutes(1);
            await using (var tx = f.Scope.Begin())
            {
                Assert.NotNull((await routing.EnterAsync(Entry, default)).Entry);
                await tx.CommitAsync(default);
            }
            Assert.Equal(1, await TicketCountAsync(f));
            Assert.Equal(1, (await quotas.ReadAsync(Character, UsageQuotaKey.TreasureCity("entries", new(2026, 12, 3)), default))?.UsedCount);
        });
    }

    [SkippableFact]
    public async Task Settled_recommended_clears_grant_tickets_at_three_six_and_nine()
    {
        await TestGameplay.RunAsync(async () =>
        {
            const int recommendedDungeon = 150;
            var clock = new TreasureClock();
            await using var f = await CreateFixtureAsync(s => s.AddSingleton<TimeProvider>(clock));
            var runs = f.Services.DungeonRuns();
            var settlements = f.Services.GetRequiredService<IDungeonClearSettlementDomainService>();
            var exits = f.Services.GetRequiredService<IDungeonExitDomainService>();
            TestParties.EnsureEntryParty(runs, [Player]);
            var cell = new MazeCell(0, 0);
            var layout = new DungeonLayout(recommendedDungeon, 0, 1, 1, cell, cell, 1, 1,
                new Dictionary<MazeCell, DungeonCellDefinition> { [cell] = DungeonCellDefinition.Fixed(1) },
                BasisLevel: 27);
            await using (var tx = f.Scope.Begin())
            {
                await f.Services.GetRequiredService<ICharacterDomainService>().Get(Character).SetLevelAsync(27, default);
                await tx.CommitAsync(default);
            }

            async Task SettleAsync(DungeonLayout selection, int level)
            {
                var runId = DungeonRunId.New();
                await using (var tx = f.Scope.Begin())
                {
                    runs.PreparePartyEntry([Player], selection, DungeonDifficulty.Normal,
                        DungeonCellSeed.CompleteEmpty(cell, 1), runId, clock.Now);
                    await tx.CommitAsync(default);
                }
                var run = runs.Find(Character)!;
                Assert.NotNull(runs.TryOpenClear(Character, runId, run.RoomVersion));
                var started = await settlements.BeginAsync(f.Session, runs.Find(Character)!, default);
                Assert.Equal(ClearSettlementStartKind.Claimed, started.Kind);
                await using (var tx = f.Scope.Begin())
                {
                    await TestEffectFootprints.Run(f.Session, effects => settlements.GrantAsync(Player.AccountId,
                        Character, recommendedDungeon, new(27, DungeonDifficulty.Normal, 1, 0), f.Session,
                        runId.Value, level, clock.Now, effects, default));
                    await tx.CommitAsync(default);
                }
                settlements.Finish(started.Attempt!);
                Assert.Equal(ClearSettlementStartKind.AlreadySettled,
                    (await settlements.BeginAsync(f.Session, runs.Find(Character)!, default)).Kind);
                await using var departure = f.Scope.Begin();
                await exits.EndWholeRunAsync(runId, default);
                await departure.CommitAsync(default);
            }

            await SettleAsync(layout, 85);
            await SettleAsync(layout with { IsPractice = true }, 27);
            Assert.Equal(0, await TicketCountAsync(f));
            for (var index = 1; index <= 10; index++)
            {
                await SettleAsync(layout, 27);
                Assert.Equal(Math.Min(3, index / 3), await TicketCountAsync(f));
            }
            clock.Now = clock.Now.AddMinutes(1);
            for (var index = 1; index <= 3; index++) await SettleAsync(layout, 27);
            Assert.Equal(4, await TicketCountAsync(f));
        });
    }

    private static async Task<LearningFixture> CreateFixtureAsync(Action<IServiceCollection>? configure = null, bool open = true)
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        using var content = ContentArchive.CreateContentProvider();
        Skip.If(await content.GetRequiredService<IDungeonDefinitionSource>().GetAsync(DungeonId, default) is null,
            "This PVF does not register DGN4107.");
        var fixture = new LearningFixture(useArchive: true, configure: services =>
        {
            services.AddSingleton(new PvfContentOptions { ArchivePath = ContentArchive.Path });
            configure?.Invoke(services);
        });
        try
        {
            await fixture.SeedAsync();
            var services = fixture.Services;
            TestGameplay.Run(services, () => services.GetRequiredService<ICharacterContainerDomainService>().Register(Character,
                new PersistentItemContainer(ContainerId.ForCharacter(Character, InventoryContainerType.Main),
                    new(InventoryContainerType.Main, 0), services.GetRequiredService<IItemDomainStore>(), fixture.Scope,
                    services.GetRequiredService<IItemPlacementRuleService>(), services.GetRequiredService<IItemSlotRuleService>())));
            services.GetRequiredService<IIndependentDropRuleService>().Initialize();
            services.GetRequiredService<IExtraDropRuleService>().Initialize();
            services.GetRequiredService<IMonsterDeclaredDropRuleService>().Initialize();
            services.GetRequiredService<IWorldDropRuleService>().Initialize();
            if (open)
            {
                await using var tx = fixture.Scope.Begin();
                await EnableAsync(services.GetRequiredService<IEventManagementDomainService>(),
                    services.GetRequiredService<TimeProvider>().GetUtcNow());
                await tx.CommitAsync(default);
            }
            return fixture;
        }
        catch
        {
            await fixture.DisposeAsync();
            throw;
        }
    }

    private static async Task EnableAsync(IEventManagementDomainService management, DateTimeOffset now)
    {
        var definition = TreasureCityEvent.Definition;
        var text = definition.InitialConfiguration;
        await management.ChangeAsync(new(definition.EventId, 0, "configure", text.Title, text.ShortName,
            text.Description, text.StartNotice, text.EndNotice, now.AddMinutes(-1), now.AddDays(1)), "test", now, default);
        await management.ChangeAsync(new(definition.EventId, 1, "enable"), "test", now, default);
    }

    private static async Task<int> TicketCountAsync(LearningFixture fixture) =>
        await CountAsync(fixture, TicketId);

    private static async Task<int> CountAsync(LearningFixture fixture, int itemId) =>
        (await fixture.Services.GetRequiredService<ICharacterContainerDomainService>()
            .GetContainer(Character, InventoryContainerType.Main).GetAllAsync(default))
        .Where(x => x.ItemId == itemId).Sum(x => x.Count);

    private sealed class TreasureClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 3, 5, 59, 0, TimeSpan.FromHours(8));
        public override DateTimeOffset GetUtcNow() => Now.ToUniversalTime();
    }
}
