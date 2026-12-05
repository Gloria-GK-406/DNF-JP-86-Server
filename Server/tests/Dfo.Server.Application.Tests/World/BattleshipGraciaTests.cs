using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Tests.Characters;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.World;

public sealed class BattleshipGraciaTests
{
    private static readonly TownAreaKey Gate = new(1, 2, 70);

    [SkippableFact]
    public async Task Real_PVF_runs_all_four_stages_and_settles_rewards_once()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        var clock = new Clock();
        await using var f = await Fixture(clock);
        await TestGameplay.RunAsync(f.Services, async () =>
        {
            var router = f.Services.GetRequiredService<IDungeonEntryRoutingDomainService>();
            var activities = f.Services.GetRequiredService<IEventManagementDomainService>();
            var battle = f.Services.GetRequiredService<IBattleshipGraciaDomainService>();
            var runs = f.Services.DungeonRuns();
            var visits = f.Services.GetRequiredService<IDungeonVisitDomainService>();
            var exits = f.Services.GetRequiredService<IDungeonExitDomainService>();
            var clear = f.Services.GetRequiredService<IDungeonClearDomainService>();
            var settlements = f.Services.GetRequiredService<IDungeonClearSettlementDomainService>();
            var cards = f.Services.GetRequiredService<IDungeonRunCardDomainService>();
            var quotas = f.Services.GetRequiredService<IUsageQuotaDomainService>();
            var delivery = f.Services.GetRequiredService<IItemDeliveryDomainService>();
            var character = f.Session.CharacterId;
            var intents = f.Services.GetRequiredService<IDungeonEntryIntentDomainService>();
            intents.Record(f.Session, Entry(BattleshipGraciaRuleService.Port).Facts.Intent);
            f.Services.GetRequiredService<ITownTransitDomainService>()
                .LeaveTown([f.Session], TownAreaDepartureReason.DungeonSelection);
            var day = new DateOnly(2026, 12, 3);
            const int first = BattleshipGraciaRuleService.Port;
            const int last = BattleshipGraciaRuleService.Bridge;

            async Task<DungeonEntryAttempt> Enter(DungeonEntryContext context, bool commit = true)
            {
                await using var tx = f.Scope.Begin();
                var result = await router.EnterAsync(context, default);
                if (commit) await tx.CommitAsync(default);
                return result;
            }

            async Task<DungeonMoveAttempt> Move(MazeCell next)
            {
                await using var tx = f.Scope.Begin();
                var move = await visits.TryMoveAsync(character, runs.Find(character)!, next, default);
                await tx.CommitAsync(default);
                return move;
            }

            async Task Follow(MazeCell target)
            {
                var run = runs.Find(character)!;
                foreach (var step in Route(run.Layout, run.CurrentCell, target))
                {
                    Assert.NotNull((await Move(step)).Visit);
                    if (step != run.Layout.BossCell)
                        await KillRoom(f);
                }
            }

            Assert.Equal(DungeonEntryFailure.OutsideOpeningHours, (await Enter(Entry(first))).Failure);
            await using (var tx = f.Scope.Begin())
            {
                await activities.ChangeAsync(new(109, 0, "enable"), "test", clock.Now, default);
                await tx.CommitAsync(default);
            }
            var info = await f.Services.GetRequiredService<IEventPlayerProjectionDomainService>()
                .ReadAtAsync(f.Session.AccountId, clock.Now, default);
            Assert.Contains(info.Information, x => x.EventId == 109);
            Assert.Equal(DungeonEntryFailure.MissingPrerequisite, (await Enter(Entry(first) with { PracticeMode = 1 })).Failure);
            Assert.Equal(DungeonEntryFailure.MissingPrerequisite, (await Enter(Entry(first) with { RequestMode = 1 })).Failure);
            Assert.Equal(DungeonEntryFailure.MissingPrerequisite, (await Enter(Entry(first) with { Facts = DungeonEntryFacts.None })).Failure);
            var peer = f.EnterWorld(2, 72, "carrier-peer");
            intents.Record(peer, DungeonEntryIntent.Interactive with { SelectionOrigin = new(1, 2, 0) });
            f.Services.GetRequiredService<ITownTransitDomainService>()
                .LeaveTown([peer], TownAreaDepartureReason.DungeonSelection);
            var port = Entry(first);
            var splitOrigins = await Enter(port with
            {
                Participants = [.. port.Participants, new(peer.AccountId, peer.CharacterId, 1, false)],
            });
            Assert.Equal(DungeonEntryFailure.MissingPrerequisite, splitOrigins.Failure);
            Assert.Equal((byte)1, splitOrigins.BlockedSlot);
            Assert.Equal(DungeonEntryFailure.MissingPrerequisite, (await Enter(Entry(first + 1))).Failure);
            await using (var tx = f.Scope.Begin())
            {
                await f.Services.GetRequiredService<ICharacterDomainService>().Get(character).SetLevelAsync(49, default);
                await tx.CommitAsync(default);
            }
            Assert.Equal(DungeonEntryFailure.LevelTooLow, (await Enter(Entry(first))).Failure);
            await using (var tx = f.Scope.Begin())
            {
                await f.Services.GetRequiredService<ICharacterDomainService>().Get(character).SetLevelAsync(85, default);
                await tx.CommitAsync(default);
            }
            Assert.NotNull((await Enter(Entry(first), commit: false)).Entry);
            Assert.Null(runs.Find(character));
            Assert.Null(await quotas.ReadAsync(character, UsageQuotaKey.BattleshipGraciaEntry(first, day), default));

            for (var id = first; id <= last; id++)
            {
                var attempt = await Enter(Entry(id));
                Assert.True(attempt.Entry is not null, $"DGN{id}: {attempt}");
                var layout = attempt.Entry!.Layout;
                Assert.IsType<DungeonRunMode.BattleshipGracia>(layout.Mode);
                Assert.False(layout.ConsumesFatigue);
                Assert.Equal(id == last ? DungeonRevivalPolicy.Forbidden : DungeonRevivalPolicy.Ordinary, layout.Mode.Capabilities.Revival);
                Assert.Equal(0, (await battle.RemainingAsync(character, clock.Now, default)).Single(x => x.DungeonId == id).Remaining);
                Assert.Equal(DungeonEntryFailure.AlreadyInDungeon, (await Enter(Entry(id))).Failure);

                if (id == first)
                {
                    var bossRoute = Route(layout, layout.StartCell, layout.BossCell);
                    foreach (var step in bossRoute.SkipLast(1))
                        Assert.NotNull((await Move(step)).Visit);
                    Assert.Equal(DungeonMoveFailure.StateRejected, (await Move(layout.BossCell)).Failure);
                    var deviceRoom = layout.Cells.Single(x => x.Value.MapCandidates.Contains(25523)).Key;
                    await Follow(deviceRoom);
                    Assert.Contains(runs.Find(character)!.Kills, x => x.MonsterCode == BattleshipGraciaRuleService.ConcealmentDevice);
                }

                await Follow(layout.BossCell);
                var boss = runs.Find(character)!;
                if (id == first)
                    Assert.All(new[] { 14990, 14991, 29996 }, code =>
                        Assert.Contains(boss.CurrentCellState.Actors, x => x.Actor.Code == code && x.BlocksClear));
                if (id == 4110)
                    Assert.Contains(boss.CurrentCellState.Actors, x => x.Actor.Code == BattleshipGraciaRuleService.AirborneKirke && !x.BlocksClear);

                await KillRoom(f, verifyMailRollback: id == first);
                boss = runs.Find(character)!;
                Assert.True(boss.CurrentCellState.IsCleared);
                Assert.NotNull(await clear.TryOpenClearAsync(f.Session.AccountId, character, boss.RunId, boss.RoomVersion, default));
                var settlement = await settlements.BeginAsync(f.Session, runs.Find(character)!, default);
                Assert.Equal(ClearSettlementStartKind.Claimed, settlement.Kind);
                Assert.NotEmpty(settlement.Attempt!.Cards.Cards.Free.Slots);
                settlements.Finish(settlement.Attempt);
                Assert.NotNull(cards.TryOpenCardLayout(character, boss.RunId));
                Assert.NotNull(await quotas.ReadAsync(character, UsageQuotaKey.BattleshipGraciaClear(id), default));
                await using (var tx = f.Scope.Begin())
                {
                    Assert.Equal(id - first + 1, await delivery.PendingQuantityAsync(character, BattleshipGraciaRuleService.Material, default));
                    Assert.Equal(id == last ? 1 : 0, await delivery.PendingQuantityAsync(character, BattleshipGraciaRuleService.Capsule, default));
                    await tx.CommitAsync(default);
                }
                await using (var tx = f.Scope.Begin())
                {
                    Assert.Single(await exits.EndWholeRunAsync(boss.RunId, default));
                    await tx.CommitAsync(default);
                }
                Assert.Null(runs.Find(character));
                Assert.Equal(DungeonEntryFailure.DailyEntryLimitReached, (await Enter(Entry(id))).Failure);
            }

            Assert.Equal(0, (await f.Services.GetRequiredService<ICharacterFatigueDomainService>()
                .BalanceOfAsync(character, default)).Used);
            clock.Now = clock.Now.AddMinutes(2);
            Assert.All(await battle.RemainingAsync(character, clock.Now, default), x => Assert.Equal(1, x.Remaining));
            Assert.NotNull((await Enter(Entry(last))).Entry);
        });

        await using var reopened = new LearningFixture(existing: f.Path, useArchive: true,
            configure: services => services.AddSingleton(new PvfContentOptions { ArchivePath = ContentArchive.Path }));
        var saved = reopened.Services.GetRequiredService<IUsageQuotaDomainService>();
        Assert.NotNull(await saved.ReadAsync(f.Session.CharacterId, UsageQuotaKey.BattleshipGraciaClear(4111), default));
    }

    private static DungeonEntryContext Entry(int dungeonId) => new(dungeonId,
        DungeonEntryFacts.None with { Intent = DungeonEntryIntent.Interactive with { SelectionOrigin = Gate } },
        0, 0, [new(new(1), new(71), 0, true)]);

    private static async Task KillRoom(LearningFixture f, bool verifyMailRollback = false)
    {
        var runs = f.Services.DungeonRuns();
        var run = runs.Find(f.Session.CharacterId)!;
        var deaths = f.Services.GetRequiredService<IMonsterDeathDomainService>();
        while (runs.Find(f.Session.CharacterId)!.CurrentCellState.Actors.FirstOrDefault(x => x.BlocksClear && !x.IsDead) is { } actor)
        {
            var request = new MonsterDeathSettlementRequest(f.Session, [f.Session], run.RunId, run.RoomVersion, actor.Sequence);
            if (verifyMailRollback && runs.Find(f.Session.CharacterId)!.CurrentCellState.Actors.Count(x => x.BlocksClear && !x.IsDead) == 1)
            {
                f.Sql("""
                    CREATE TRIGGER reject_battleship_mail BEFORE INSERT ON mailbox_messages
                    WHEN NEW.receiver_character_id=71
                    BEGIN SELECT RAISE(ABORT,'battleship test mail failure'); END
                    """);
                await Assert.ThrowsAsync<Microsoft.Data.Sqlite.SqliteException>(async () =>
                {
                    await using var tx = f.Scope.Begin();
                    await TestEffectFootprints.Run(request.Participants, cap => deaths.SettleAsync(request, cap, default));
                    await tx.CommitAsync(default);
                });
                Assert.False(runs.Find(f.Session.CharacterId)!.CurrentCellState.FindActor(actor.Sequence)!.IsDead);
                Assert.Equal(0, f.Scalar("SELECT COUNT(*) FROM character_daily_counters WHERE counter_key LIKE 'battleship-gracia.clear.%' OR counter_key LIKE 'battleship-gracia.reward.%'"));
                Assert.Equal(0, f.Scalar("SELECT COUNT(*) FROM mailbox_messages"));
                f.Sql("DROP TRIGGER reject_battleship_mail");
            }
            await using (var tx = f.Scope.Begin())
            {
                var result = await TestEffectFootprints.Run(request.Participants, cap => deaths.SettleAsync(request, cap, default));
                Assert.True(result.Participants.Count == 1, $"DGN{run.Layout.DungeonId} map {run.CurrentRoomMapId} actor {actor.Actor.Code} ({actor.Sequence}) did not settle.");
                await tx.CommitAsync(default);
            }
            await using (var tx = f.Scope.Begin())
            {
                var repeated = await TestEffectFootprints.Run(request.Participants, cap => deaths.SettleAsync(request, cap, default));
                Assert.Empty(repeated.Participants);
                await tx.CommitAsync(default);
            }
        }
    }

    private static MazeCell[] Route(DungeonLayout layout, MazeCell start, MazeCell target)
    {
        var visited = new HashSet<MazeCell> { start };
        var pending = new Queue<(MazeCell Cell, MazeCell[] Path)>();
        pending.Enqueue((start, []));
        while (pending.TryDequeue(out var next))
        {
            if (next.Cell == target) return next.Path;
            foreach (var candidate in layout.Cells.Keys.Where(cell => layout.CanTraverse(next.Cell, cell) && visited.Add(cell)))
                pending.Enqueue((candidate, [.. next.Path, candidate]));
        }
        throw new InvalidDataException($"DGN{layout.DungeonId} has no route from {start} to {target}.");
    }

    private static async Task<LearningFixture> Fixture(Clock clock)
    {
        var f = new LearningFixture(useArchive: true, configure: services =>
        {
            services.AddSingleton<TimeProvider>(clock);
            services.AddSingleton(new PvfContentOptions { ArchivePath = ContentArchive.Path });
        });
        await f.SeedAsync();
        f.Services.GetRequiredService<IIndependentDropRuleService>().Initialize();
        f.Services.GetRequiredService<IExtraDropRuleService>().Initialize();
        f.Services.GetRequiredService<IMonsterDeclaredDropRuleService>().Initialize();
        f.Services.GetRequiredService<IWorldDropRuleService>().Initialize();
        return f;
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 4, 5, 59, 0, TimeSpan.FromHours(8));
        public override DateTimeOffset GetUtcNow() => Now.ToUniversalTime();
    }
}
