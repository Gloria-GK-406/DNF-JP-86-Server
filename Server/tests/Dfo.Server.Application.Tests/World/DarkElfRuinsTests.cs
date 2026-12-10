using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.Tests.Characters;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Application.Tests.World;

public sealed class DarkElfRuinsTests
{
    [SkippableFact]
    public async Task Monster_death_integration_freezes_once_and_awards_no_kill_experience()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        var clock = new Clock { Now = new(2026, 10, 26, 10, 0, 0, TimeSpan.FromHours(8)) };
        await using var f = await Fixture(clock);
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            var runs = f.Services.DungeonRuns();
            var character = f.Services.GetRequiredService<ICharacterDomainService>().Get(Character);
            var before = await character.ProgressAsync(default);
            var cell = new MazeCell(0, 0);
            var layout = new DungeonLayout(5006, 0, 1, 1, cell, cell, 53009, 1,
                new Dictionary<MazeCell, DungeonCellDefinition> { [cell] = DungeonCellDefinition.Fixed(53009) })
                { Mode = new DungeonRunMode.DarkElfRuins(new(new(2026, 10, 26), false, 1)), ConsumesFatigue = false, ExperienceWeight = 0 };
            DungeonRunState run;
            await using (var tx = f.Scope.Begin())
            {
                run = runs.PreparePartyEntry([new(new(1), Character, 0, true)], layout, DungeonDifficulty.Normal,
                    new(cell, 53009, 1, [new(1, new(56349, 85, 3), false, false, [])], []), DungeonRunId.New(), clock.Now).Run;
                await tx.CommitAsync(default);
            }
            var request = new MonsterDeathSettlementRequest(f.Session, [f.Session], run.RunId, run.RoomVersion, 1);
            var deaths = f.Services.GetRequiredService<IMonsterDeathDomainService>();
            for (var i = 0; i < 2; i++)
                await using (var tx = f.Scope.Begin())
                {
                    var result = await TestEffectFootprints.Run(request.Participants, cap => deaths.SettleAsync(request, cap, default));
                    Assert.Equal(i == 0 ? 1 : 0, result.Participants.Count);
                    await tx.CommitAsync(default);
                }
            Assert.Equal(before, await character.ProgressAsync(default));
            Assert.Single(runs.Find(Character)!.Kills);
            var store = f.Services.GetRequiredService<IDarkElfRuinsDomainStore>();
            Assert.NotNull(await store.RewardAsync(Character, run.RunId.Value, default));
            Assert.Equal(1, (await store.ReadAsync(Character, default)).Clears);
        });
    }
    [SkippableFact]
    public async Task The_real_guardian_dummy_is_a_level_scaled_combatant_that_blocks_its_own_room_clear()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        var clock = new Clock { Now = new(2026, 10, 26, 10, 0, 0, TimeSpan.FromHours(8)) };
        await using var f = await Fixture(clock);
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            var rules = f.Services.GetRequiredService<IDarkElfRuinsRuleService>();
            var entry = await rules.EntryAsync(5008, DayOfWeek.Monday, default);
            int SeedForTicket(int ticket) => Enumerable.Range(0, 100_000)
                .First(seed => new Random(seed).Next(10000) == ticket);
            var hitSeed = SeedForTicket(1499);
            var missSeed = SeedForTicket(1500);
            var firstEntry = new DarkElfRuinsProgress(License: 3);
            var laterEntry = firstEntry with { MonthlyEntries = 24 };
            var maze = rules.ChooseMaze(entry, [firstEntry, laterEntry], hitSeed);
            Assert.True(maze.Guardian);
            Assert.False(rules.ChooseMaze(entry,
                [firstEntry, laterEntry with { Guardians = 2 }], hitSeed).Guardian);
            Assert.False(rules.ChooseMaze(entry,
                [laterEntry, laterEntry], missSeed).Guardian);
            var twoStar = await rules.EntryAsync(5007, DayOfWeek.Monday, default);
            Assert.False(rules.ChooseMaze(twoStar, [firstEntry], hitSeed).Guardian);
            var layout = await f.Services.GetRequiredService<IDungeonStructureRuleService>().ResolveAsync(5008,
                DungeonEntryFacts.None with { RequiredMazeIndex = maze.Index, Difficulty = DungeonDifficulty.Tier2 }, 1, default);
            layout = rules.PrepareLayout(layout!, 85, new(new(2026, 10, 26), true, 3));
            var actors = f.Services.GetRequiredService<IDungeonRoomActorSource>();
            var found = false;
            foreach (var (cell, declaration) in layout.Cells)
                foreach (var map in declaration.MapCandidates.Concat(declaration.BossMapCandidates).Distinct())
                {
                    if (!(await actors.GetAsync(map, default)).Any(x => rules.IsGuardian(x.Code))) continue;
                    var seed = await f.Services.GetRequiredService<IDungeonCellFactory>().CreateAsync(
                        new(DungeonRunId.New(), layout, cell, map, DungeonDifficulty.Tier2, clock.Now,
                            [new(new(1), Character, 0, true)]), default);
                    var guardian = Assert.Single(seed.Actors, x => rules.IsGuardian(x.Actor.Code));
                    Assert.True(guardian.Actor.Declaration!.IsDummy);
                    Assert.True(guardian.RequiredCombatant);
                    Assert.True(guardian.IsMonster);
                    Assert.True(guardian.BlocksClear);
                    Assert.Equal(85, guardian.Actor.Level);
                    Assert.False(new DungeonCellState(cell, map, 0, seed.FirstActorSequence, seed.Actors, []).IsCleared);
                    if (!found)
                    {
                        var runs = f.Services.DungeonRuns();
                        await using (var tx = f.Scope.Begin())
                        {
                            runs.PreparePartyEntry([new(new(1), Character, 0, true)],
                                layout with { StartCell = cell, StartRoomMapId = map }, DungeonDifficulty.Tier2,
                                seed, DungeonRunId.New(), clock.Now);
                            await tx.CommitAsync(default);
                        }
                        var death = Assert.IsType<DungeonActorDeathClaim>(runs.TryClaimActorDeath(Character, guardian.Sequence));
                        var committed = Assert.IsType<DungeonRunState>(runs.CommitActorDeath(death));
                        Assert.True(committed.CurrentCellState.FindActor(guardian.Sequence)!.IsDead);
                        Assert.Contains(committed.Kills, kill => kill.MonsterCode == guardian.Actor.Code);
                        Assert.Null(runs.TryClaimActorDeath(Character, guardian.Sequence));
                    }
                    found = true;
                }
            Assert.True(found);
        });
    }
    private static readonly CharacterId Character = new(71);
    [SkippableFact]
    public async Task Alicia_portal_uses_only_its_declared_direction_after_clearing_the_source_and_grants_no_guardian_reward()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        var clock = new Clock { Now = new(2026, 10, 26, 10, 0, 0, TimeSpan.FromHours(8)) };
        await using var f = await Fixture(clock);
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            var structures = f.Services.GetRequiredService<IDungeonStructureRuleService>();
            var rules = f.Services.GetRequiredService<IDarkElfRuinsRuleService>();
            var layout = await structures.ResolveAsync(5008, DungeonEntryFacts.None with { RequiredMazeIndex = 1, Difficulty = (DungeonDifficulty)2 }, 123, default);
            layout = rules.PrepareLayout(layout!, 85, new(new(2026, 10, 26), true, 3));
            var warp = Assert.Single(layout.Warps);
            Assert.Equal(layout.StartCell, warp.Key);
            var runs = f.Services.DungeonRuns();
            await using (var tx = f.Scope.Begin())
            {
                runs.PreparePartyEntry([new(new(1), Character, 0, true)], layout, (DungeonDifficulty)2,
                    new(warp.Key, layout.StartRoomMapId, 1, [new(1, new(56349, 85, 0), false, false, [])], []), DungeonRunId.New(), clock.Now);
                await tx.CommitAsync(default);
            }
            var visits = f.Services.GetRequiredService<IDungeonVisitDomainService>();
            await using (var tx = f.Scope.Begin())
                Assert.Null((await visits.TryMoveAsync(Character, runs.Find(Character)!, warp.Value, default)).Visit);
            var death = runs.TryClaimActorDeath(Character, 1)!;
            Assert.NotNull(runs.CommitActorDeath(death));
            await using (var tx = f.Scope.Begin())
            {
                Assert.NotNull((await visits.TryMoveAsync(Character, runs.Find(Character)!, warp.Value, default)).Visit);
                await tx.CommitAsync(default);
            }
            Assert.Equal(warp.Value, runs.Find(Character)!.CurrentCell);
            Assert.False(layout.CanTraverse(warp.Value, warp.Key));
            var reward = rules.FreezeReward(await rules.EntryAsync(5008, DayOfWeek.Monday, default), false, 0, 1);
            Assert.False(reward.GuardianDefeated); Assert.Empty(reward.Guardian);
            Assert.Equal(2, reward.Daily.Count);
        });
    }

    private static DungeonEntryContext Entry(int dungeon = 5006, DungeonDifficulty tier = DungeonDifficulty.Normal) =>
        new(dungeon, DungeonEntryFacts.None with { Difficulty = tier }, 0, 0, [new(new(1), Character, 0, true)]);

    [SkippableFact]
    public async Task Party_admission_refusal_does_not_charge_any_member_and_success_commits_both()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        await using var f = await Fixture(new Clock { Now = new(2026, 10, 26, 10, 0, 0, TimeSpan.FromHours(8)) });
        var peer = f.EnterWorld(2, 72, "ruins-member");
        RegisterMainInventory(f, peer.CharacterId);
        f.Sql("INSERT INTO character_invisible_flags(character_id,slot_index,flag_value) VALUES(71,2656,1),(72,2656,1)");
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            var domain = f.Services.GetRequiredService<IDarkElfRuinsDomainService>();
            var router = f.Services.GetRequiredService<IDungeonEntryRoutingDomainService>();
            var runs = f.Services.DungeonRuns();
            var parties = f.Services.GetRequiredService<IPartyService>();
            var entry = Entry() with { Participants = [new(new(1), Character, 0, true), new(new(2), new(72), 1, false)] };
            TestParties.Form(parties, entry.Participants);
            var cost = await EntryCost(f, entry.DungeonId);
            await using (var tx = f.Scope.Begin())
            {
                var result = await router.EnterAsync(entry, default);
                Assert.Equal(DungeonEntryFailure.MissingRequiredItem, result.Failure);
                Assert.Equal((byte)1, result.BlockedSlot);
                await tx.CommitAsync(default);
            }
            Assert.Equal(cost.Count * 2, await EntryBalance(f, f.Session, cost.ItemId));
            Assert.Equal(0, await EntryBalance(f, peer, cost.ItemId));
            Assert.Null(runs.Find(Character)); Assert.Null(runs.Find(new CharacterId(72)));
            Assert.Equal(2, (await domain.SelectionAsync(Character, default)).Remaining);
            Assert.Equal(2, (await domain.SelectionAsync(new(72), default)).Remaining);
            await using (var tx = f.Scope.Begin())
            {
                await f.Services.GetRequiredService<IItemGrantDomainService>().GrantAllPersistentAsync(peer.CharacterId, cost.ItemId, cost.Count, default);
                var result = await router.EnterAsync(entry, default);
                Assert.True(result.Entry is not null, result.ToString());
                await tx.CommitAsync(default);
            }
            Assert.Equal(cost.Count, await EntryBalance(f, f.Session, cost.ItemId));
            Assert.Equal(0, await EntryBalance(f, peer, cost.ItemId));
            Assert.IsType<DungeonRunMode.DarkElfRuins>(runs.Find(Character)!.Layout.Mode);
            Assert.Equal(runs.Find(Character)!.RunId, runs.Find(new CharacterId(72))!.RunId);
            Assert.Equal(1, (await domain.SelectionAsync(Character, default)).Remaining);
            Assert.Equal(1, (await domain.SelectionAsync(new(72), default)).Remaining);
        });
    }

    [SkippableFact]
    public async Task Monthly_quota_resets_at_the_first_daily_boundary_without_resetting_license()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        var clock = new Clock { Now = new(2026, 11, 1, 5, 59, 0, TimeSpan.FromHours(8)) };
        await using var f = await Fixture(clock, dungeonId: 5008);
        f.Sql("INSERT INTO character_invisible_flags(character_id,slot_index,flag_value) VALUES(71,2656,1)");
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            var store = f.Services.GetRequiredService<IDarkElfRuinsDomainStore>();
            var domain = f.Services.GetRequiredService<IDarkElfRuinsDomainService>();
            await using (var tx = f.Scope.Begin())
            {
                Assert.True(await store.CompareExchangeAsync(Character, new(),
                    new(3, 7, new(2026, 10, 31), 2, new(2026, 10, 1), 30, 2, 1), default));
                await tx.CommitAsync(default);
            }
            Assert.Equal(0, (await domain.SelectionAsync(Character, default)).Remaining);
            clock.Now = clock.Now.AddMinutes(1);
            Assert.Equal(2, (await domain.SelectionAsync(Character, default)).Remaining);
            await using (var tx = f.Scope.Begin())
            {
                Assert.NotNull((await domain.EnterAsync(Entry(5008, (DungeonDifficulty)2), default)).Entry);
                await tx.CommitAsync(default);
            }
            var state = await store.ReadAsync(Character, default);
            Assert.Equal(3, state.License); Assert.Equal(7, state.Clears);
            Assert.Equal(new DateOnly(2026, 11, 1), state.Month);
            Assert.Equal(1, state.MonthlyEntries); Assert.Equal(1, state.Entries);
            Assert.Equal(f.Services.DungeonRuns().Find(Character)!.Layout.Mode is DungeonRunMode.DarkElfRuins { Plan.Guardian: true } ? 1 : 0, state.Guardians);
        });
    }

    [SkippableFact]
    public async Task Guardian_clear_across_month_end_settles_each_member_and_recovers_only_the_unclaimed_reward()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        var clock = new Clock { Now = new(2027, 2, 1, 5, 59, 0, TimeSpan.FromHours(8)) };
        await using var f = await Fixture(clock, dungeonId: 5018);
        var peer = f.EnterWorld(2, 72, "ruins-month-member");
        RegisterMainInventory(f, peer.CharacterId);
        var runId = DungeonRunId.New();
        var gameDay = new DateOnly(2027, 1, 31);
        var january = new DarkElfRuinsProgress(3, 7, gameDay, 2, new(2027, 1, 1), 25, 2, 1);
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            var roster = new DungeonRunParticipant[]
            {
                new(f.Session.AccountId, Character, 0, true),
                new(peer.AccountId, peer.CharacterId, 1, false),
            };
            TestParties.Form(f.Services.GetRequiredService<IPartyService>(), roster);
            var runs = f.Services.DungeonRuns();
            var domain = f.Services.GetRequiredService<IDarkElfRuinsDomainService>();
            var store = f.Services.GetRequiredService<IDarkElfRuinsDomainStore>();
            var start = new MazeCell(0, 0);
            var boss = new MazeCell(1, 0);
            var layout = new DungeonLayout(5018, 1, 2, 1, start, boss, 53009, 1,
                new Dictionary<MazeCell, DungeonCellDefinition>
                {
                    [start] = DungeonCellDefinition.Fixed(53009),
                    [boss] = DungeonCellDefinition.Fixed(53010),
                })
            {
                Mode = new DungeonRunMode.DarkElfRuins(new(gameDay, true, 3)),
                ExperienceWeight = 0,
                ConsumesFatigue = false,
            };
            DungeonRunState run;
            await using (var tx = f.Scope.Begin())
            {
                Assert.True(await store.CompareExchangeAsync(Character, new(), january, default));
                Assert.True(await store.CompareExchangeAsync(peer.CharacterId, new(), january with { Clears = 2 }, default));
                run = runs.PreparePartyEntry(roster, layout, DungeonDifficulty.Tier2,
                    new(start, 53009, 1, [new(1, new(61379, 85, 0), false, false, [])], []), runId, clock.Now).Run;
                await tx.CommitAsync(default);
            }
            var guardianDeath = Assert.IsType<DungeonActorDeathClaim>(runs.TryClaimActorDeath(Character, 1));
            Assert.NotNull(runs.CommitActorDeath(guardianDeath));
            run = Assert.IsType<DungeonRunState>(runs.TryMove(Character, runId, run.RoomVersion, boss,
                new(boss, 53010, 2, [new(2, new(56349, 85, 3), false, false, [])], [])));
            Assert.Equal(boss, runs.Find(peer.CharacterId)!.CurrentCell);
            Assert.Equal(0, (await domain.SelectionAsync(Character, default)).Remaining);
            clock.Now = clock.Now.AddMinutes(1);
            Assert.Equal(2, (await domain.SelectionAsync(Character, default)).Remaining);
            Assert.Equal((byte)DayOfWeek.Monday, (await domain.SelectionAsync(peer.CharacterId, default)).DayIndex);

            var request = new MonsterDeathSettlementRequest(f.Session, [f.Session, peer], runId, run.RoomVersion, 2);
            var deaths = f.Services.GetRequiredService<IMonsterDeathDomainService>();
            await using (var tx = f.Scope.Begin())
            {
                var result = await TestEffectFootprints.Run(request.Participants, cap => deaths.SettleAsync(request, cap, default));
                Assert.Equal(2, result.Participants.Count);
                await tx.CommitAsync(default);
            }
            Assert.NotNull(runs.TryOpenClear(Character, runId, run.RoomVersion));
            var rules = f.Services.GetRequiredService<IDarkElfRuinsRuleService>();
            var entry = await rules.EntryAsync(5018, gameDay.DayOfWeek, default);
            Assert.False((await rules.EntryAsync(5018, DayOfWeek.Monday, default)).Open);
            foreach (var session in request.Participants)
            {
                var reward = Assert.IsType<DarkElfRuinsReward>(await store.RewardAsync(session.CharacterId, runId.Value, default));
                Assert.True(reward.GuardianDefeated);
                Assert.Equal(entry.DailyReward with { Count = entry.DailyReward.Count * 2 }, reward.Daily);
            }
            Assert.Equal(january with { License = 4, Clears = 0, Revision = 2 }, await store.ReadAsync(Character, default));
            Assert.Equal(january with { Clears = 3, Revision = 2 }, await store.ReadAsync(peer.CharacterId, default));

            await using (var tx = f.Scope.Begin())
            {
                Assert.Equal(1, (await domain.ResultAsync(f.Session, default))!.PresentationStage);
                Assert.Equal(2, (await domain.ResultAsync(f.Session, default))!.PresentationStage);
                Assert.False(await domain.ClaimAsync(peer, default));
                Assert.True(await domain.ClaimAsync(f.Session, default));
                Assert.True(await domain.ClaimAsync(f.Session, default));
                Assert.Equal(2, (await runs.EndRunAsync(runId)).Count);
                await tx.CommitAsync(default);
            }
            Assert.Equal(entry.DailyReward.Count * 2, await Count(f, entry.DailyReward.ItemId));
            Assert.Equal(0, await Count(f, entry.DailyReward.ItemId, peer.CharacterId));
        });

        await using var restarted = new LearningFixture(existing: f.Path, configure: services =>
        {
            services.AddSingleton(new PvfContentOptions { ArchivePath = ContentArchive.Path });
            services.AddSingleton<TimeProvider>(clock);
        });
        var reconnected = restarted.EnterWorld(2, 72, "ruins-month-rejoin");
        RegisterMainInventory(restarted, reconnected.CharacterId);
        await TestGameplay.RunAsync(restarted.Services, async () =>
        {
            var store = restarted.Services.GetRequiredService<IDarkElfRuinsDomainStore>();
            var domain = restarted.Services.GetRequiredService<IDarkElfRuinsDomainService>();
            var peerReward = (await store.RewardAsync(reconnected.CharacterId, runId.Value, default))!;
            Assert.False(peerReward.Claimed);
            await using (var tx = restarted.Scope.Begin())
            {
                await domain.RecoverRewardsAsync(reconnected, default);
                await domain.RecoverRewardsAsync(reconnected, default);
                await tx.CommitAsync(default);
            }
            Assert.Empty(await store.PendingRewardsAsync(reconnected.CharacterId, default));
            Assert.Equal(peerReward.Daily.Count, await Count(restarted, peerReward.Daily.ItemId, reconnected.CharacterId));
        });
    }

    [SkippableFact]
    public async Task Entry_cost_and_daily_limit_are_atomic_persistent_and_reset_at_six()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        var clock = new Clock { Now = new(2026, 10, 26, 23, 0, 0, TimeSpan.FromHours(8)) };
        await using var f = await Fixture(clock);
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            var domain = f.Services.GetRequiredService<IDarkElfRuinsDomainService>();
            var runs = f.Services.DungeonRuns();
            var cost = await EntryCost(f, Entry().DungeonId);
            await using (var tx = f.Scope.Begin())
                Assert.Equal(DungeonEntryFailure.MissingPrerequisite, (await domain.EnterAsync(Entry(), default)).Failure);
            f.Sql("INSERT INTO character_invisible_flags(character_id,slot_index,flag_value) VALUES(71,2656,1)");
            await using (var tx = f.Scope.Begin())
            {
                var attempt = await domain.EnterAsync(Entry(), default);
                Assert.True(attempt.Entry is not null, attempt.ToString());
            }
            Assert.Null(runs.Find(Character));
            Assert.Equal(cost.Count * 2, await EntryBalance(f, f.Session, cost.ItemId));
            Assert.Equal(2, (await domain.SelectionAsync(Character, default)).Remaining);
            await using (var tx = f.Scope.Begin())
            {
                Assert.Equal(DungeonEntryFailure.OutsideOpeningHours, (await domain.EnterAsync(Entry(5016), default)).Failure);
                Assert.Equal(DungeonEntryFailure.DifficultyNotUnlocked,
                    (await domain.EnterAsync(Entry(5007, (DungeonDifficulty)1), default)).Failure);
                Assert.Equal(DungeonEntryFailure.MissingPrerequisite, (await domain.EnterAsync(Entry() with { PracticeMode = 1 }, default)).Failure);
            }
            for (var i = 0; i < 2; i++)
            {
                await using (var tx = f.Scope.Begin())
                {
                    var attempt = await domain.EnterAsync(Entry(), default);
                    Assert.NotNull(attempt.Entry);
                    Assert.Equal(0, attempt.Entry!.Layout.ExperienceWeight);
                    Assert.False(attempt.Entry.Layout.ConsumesFatigue);
                    await tx.CommitAsync(default);
                }
                await using var leave = f.Scope.Begin();
                Assert.True(await runs.EndAsync(Character, runs.Find(Character)!.RunId));
                await leave.CommitAsync(default);
            }
            Assert.Equal(0, await EntryBalance(f, f.Session, cost.ItemId));
            await using (var tx = f.Scope.Begin())
                Assert.Equal(DungeonEntryFailure.DailyEntryLimitReached, (await domain.EnterAsync(Entry(), default)).Failure);
            Assert.Equal(0, (await domain.SelectionAsync(Character, default)).Remaining);
            Assert.Equal(2, (await domain.SelectionAsync(new(72), default)).Remaining);
            Assert.Equal(0, (await f.Services.GetRequiredService<ICharacterFatigueDomainService>().BalanceOfAsync(Character, default)).Used);
            clock.Now = new(2026, 10, 27, 5, 59, 0, TimeSpan.FromHours(8));
            Assert.Equal(0, (await domain.SelectionAsync(Character, default)).Remaining);
            clock.Now = clock.Now.AddMinutes(1);
            Assert.Equal(2, (await domain.SelectionAsync(Character, default)).Remaining);
            Assert.Equal((byte)DayOfWeek.Tuesday, (await domain.SelectionAsync(Character, default)).DayIndex);
            await using var restarted = new LearningFixture(existing: f.Path,
                configure: s => s.AddSingleton<TimeProvider>(clock));
            Assert.Equal(2, (await restarted.Services.GetRequiredService<IDarkElfRuinsDomainStore>().ReadAsync(Character, default)).Entries);
        });
    }

    [SkippableTheory]
    [InlineData(2, 0)]
    [InlineData(2, 4)]
    [InlineData(3, 0)]
    [InlineData(4, 0)]
    public async Task Licensed_star_selects_effective_difficulty_even_when_client_keeps_another_ordinary_tier(int license, byte requested)
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        var clock = new Clock { Now = new(2026, 10, 26, 23, 0, 0, TimeSpan.FromHours(8)) };
        var dungeonId = 5005 + license;
        await using var f = await Fixture(clock, dungeonId);
        f.Sql("INSERT INTO character_invisible_flags(character_id,slot_index,flag_value) VALUES(71,2656,1)");
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            var store = f.Services.GetRequiredService<IDarkElfRuinsDomainStore>();
            var domain = f.Services.GetRequiredService<IDarkElfRuinsDomainService>();
            await using (var tx = f.Scope.Begin())
            {
                Assert.True(await store.CompareExchangeAsync(Character, new(),
                    new(license, 0, new(2026, 10, 26), 0, new(2026, 10, 1), 0, 0, 1), default));
                await tx.CommitAsync(default);
            }
            await using (var tx = f.Scope.Begin())
            {
                var attempt = await domain.EnterAsync(Entry(dungeonId, (DungeonDifficulty)requested), default);
                Assert.True(attempt.Entry is not null, attempt.ToString());
                var run = attempt.Entry!.Visits[Character].Run;
                Assert.Equal((DungeonDifficulty)(license - 1), run.Difficulty);
                Assert.Equal(license, Assert.IsType<DungeonRunMode.DarkElfRuins>(run.Layout.Mode).Plan.License);
                await tx.CommitAsync(default);
            }
            var cost = await EntryCost(f, dungeonId);
            Assert.Equal(cost.Count, await EntryBalance(f, f.Session, cost.ItemId));
            Assert.Equal(1, (await domain.SelectionAsync(Character, default)).Remaining);
        });
    }

    [SkippableFact]
    public async Task Exhausted_daily_quota_takes_precedence_over_tier_and_difficulty_without_charging()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        var clock = new Clock { Now = new(2026, 10, 26, 23, 0, 0, TimeSpan.FromHours(8)) };
        await using var f = await Fixture(clock);
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            var store = f.Services.GetRequiredService<IDarkElfRuinsDomainStore>();
            var domain = f.Services.GetRequiredService<IDarkElfRuinsDomainService>();
            var exhausted = new DarkElfRuinsProgress(2, 0, new(2026, 10, 26), 2, new(2026, 10, 1), 2, 0, 1);
            await using (var tx = f.Scope.Begin())
            {
                Assert.True(await store.CompareExchangeAsync(Character, new(), exhausted, default));
                await tx.CommitAsync(default);
            }
            foreach (var entry in new[] { Entry(5007), Entry(5008, DungeonDifficulty.Tier2) })
                await using (var tx = f.Scope.Begin())
                {
                    Assert.Equal(DungeonEntryFailure.DailyEntryLimitReached, (await domain.EnterAsync(entry, default)).Failure);
                    await tx.CommitAsync(default);
                }
            Assert.Equal(exhausted, await store.ReadAsync(Character, default));
            var cost = await EntryCost(f, Entry().DungeonId);
            Assert.Equal(cost.Count * 2, await EntryBalance(f, f.Session, cost.ItemId));
            Assert.Null(f.Services.DungeonRuns().Find(Character));
        });
    }

    [SkippableFact]
    public async Task Clear_freezes_one_reward_then_requires_result_ack_and_recovers_unclaimed_after_exit()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        var clock = new Clock { Now = new(2026, 10, 26, 10, 0, 0, TimeSpan.FromHours(8)) };
        await using var f = await Fixture(clock);
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            var runs = f.Services.DungeonRuns();
            var domain = f.Services.GetRequiredService<IDarkElfRuinsDomainService>();
            var store = f.Services.GetRequiredService<IDarkElfRuinsDomainStore>();
            var cell = new MazeCell(0, 0);
            var layout = new DungeonLayout(5006, 0, 1, 1, cell, cell, 53009, 123,
                new Dictionary<MazeCell, DungeonCellDefinition> { [cell] = DungeonCellDefinition.Fixed(53009) })
                { Mode = new DungeonRunMode.DarkElfRuins(new(new(2026, 10, 26), false, 1)), ConsumesFatigue = false, ExperienceWeight = 0 };
            DungeonRunState run;
            await using (var tx = f.Scope.Begin())
            {
                run = runs.PreparePartyEntry([new(new(1), Character, 0, true)], layout, DungeonDifficulty.Normal,
                    new(cell, 53009, 1, [new(1, new(56349, 85, 3), false, false, [])], []), DungeonRunId.New(), clock.Now).Run;
                await tx.CommitAsync(default);
            }
            await using (var tx = f.Scope.Begin()) Assert.False(await domain.ClaimAsync(f.Session, default));
            var claim = runs.TryClaimActorDeath(Character, 1)!;
            await using (var tx = f.Scope.Begin()) await domain.CompleteClearAsync(claim, [f.Session], default);
            Assert.Null(await store.RewardAsync(Character, run.RunId.Value, default));
            Assert.Equal(0, (await store.ReadAsync(Character, default)).Clears);
            await using (var tx = f.Scope.Begin())
            {
                await domain.CompleteClearAsync(claim, [f.Session], default);
                await domain.CompleteClearAsync(claim, [f.Session], default);
                await tx.CommitAsync(default);
            }
            Assert.NotNull(runs.CommitActorDeath(claim));
            Assert.NotNull(runs.TryOpenClear(Character, run.RunId, run.RoomVersion));
            Assert.Equal(1, (await store.ReadAsync(Character, default)).Clears);
            await using (var tx = f.Scope.Begin())
            {
                Assert.Equal(1, (await domain.ResultAsync(f.Session, default))!.PresentationStage);
                Assert.False(await domain.ClaimAsync(f.Session, default));
                Assert.Equal(2, (await domain.ResultAsync(f.Session, default))!.PresentationStage);
                await tx.CommitAsync(default);
            }
            f.Sql("""
                CREATE TRIGGER fail_ruins_reward_write BEFORE INSERT ON item_slots
                WHEN NEW.owner_scope='character' AND NEW.owner_id=71
                BEGIN SELECT RAISE(ABORT, 'ruins reward slot write failed'); END;
                """);
            await using (var tx = f.Scope.Begin())
                await Assert.ThrowsAsync<Microsoft.Data.Sqlite.SqliteException>(
                    () => domain.ClaimAsync(f.Session, default).AsTask());
            f.Sql("DROP TRIGGER fail_ruins_reward_write;");
            Assert.False((await store.RewardAsync(Character, run.RunId.Value, default))!.Claimed);
            Assert.Equal(0, await Count(f, 10155143));
            await using (var tx = f.Scope.Begin())
            {
                Assert.True(await runs.EndAsync(Character, run.RunId));
                await domain.RecoverRewardsAsync(f.Session, default);
                await domain.RecoverRewardsAsync(f.Session, default);
                await tx.CommitAsync(default);
            }
            Assert.True((await store.RewardAsync(Character, run.RunId.Value, default))!.Claimed);
            Assert.Empty(await store.PendingRewardsAsync(Character, default));
            Assert.Equal(1, await Count(f, 10155143));
            Assert.Equal(1, await Count(f, 10155137));
        });
    }

    private static async Task<int> Count(LearningFixture f, int item, CharacterId? character = null) =>
        (await f.Services.GetRequiredService<ICharacterContainerDomainService>().GetContainer(character ?? Character, InventoryContainerType.Main)
            .GetAllAsync(default)).Where(x => x.ItemId == item).Sum(x => x.Count);

    private static async Task<DungeonRequiredItem> EntryCost(LearningFixture f, int dungeonId)
    {
        var definitions = f.Services.GetRequiredService<IDungeonDefinitionSource>();
        return Assert.Single((await definitions.GetAsync(dungeonId, default))!.RequiredItems);
    }

    private static async Task<int> EntryBalance(LearningFixture f, SelectedSessionIdentity session, int itemId)
    {
        var inventory = f.Services.GetRequiredService<ICharacterBusinessInventoryDomainService>();
        var carried = await inventory.FindCarriedItemsAsync(session.CharacterId, itemId, default) ?? [];
        var shared = await inventory.GetPersistentStore(new(InventoryOwnerType.Account, session.AccountId.Value),
            BusinessInventoryStoreKind.Item).GetContainer(BusinessInventorySpace.SharedMaterial).GetAllAsync(default);
        return carried.Sum(item => item.Count) + shared.Where(item => item.ItemId == itemId).Sum(item => item.Count);
    }

    private static async Task<LearningFixture> Fixture(Clock clock, int dungeonId = 5006)
    {
        var f = new LearningFixture(useArchive: true, configure: s =>
        {
            s.AddSingleton(new PvfContentOptions { ArchivePath = ContentArchive.Path });
            s.AddSingleton<TimeProvider>(clock);
        });
        await f.SeedAsync();
        RegisterMainInventory(f, Character);
        f.Services.GetRequiredService<IIndependentDropRuleService>().Initialize();
        f.Services.GetRequiredService<IExtraDropRuleService>().Initialize();
        f.Services.GetRequiredService<IMonsterDeclaredDropRuleService>().Initialize();
        f.Services.GetRequiredService<IWorldDropRuleService>().Initialize();
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            await using var tx = f.Scope.Begin();
            var cost = await EntryCost(f, dungeonId);
            await f.Services.GetRequiredService<IItemGrantDomainService>().GrantAllPersistentAsync(Character, cost.ItemId, cost.Count * 2, default);
            await tx.CommitAsync(default);
        });
        return f;
    }

    private static void RegisterMainInventory(LearningFixture f, CharacterId character)
    {
        var containers = f.Services.GetRequiredService<ICharacterContainerDomainService>();
        TestGameplay.Run(f.Services, () => containers.Register(character, new PersistentItemContainer(
            ContainerId.ForCharacter(character, InventoryContainerType.Main), new(InventoryContainerType.Main, 0),
            f.Services.GetRequiredService<IItemDomainStore>(), f.Scope,
            f.Services.GetRequiredService<IItemPlacementRuleService>(), f.Services.GetRequiredService<IItemSlotRuleService>())));
    }
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; }
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
