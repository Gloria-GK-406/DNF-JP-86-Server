using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Tests.Characters;
using Dfo.Server.Application.Tests.Support;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.World;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.World;

public sealed class AncientGateGuardianRewardTests
{
    private const int Equipment = 101020545;

    [SkippableFact]
    public async Task Attempts_follow_character_across_variants_and_reset_only_at_the_game_day_boundary()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        var clock = new GateClock();
        var draws = new RecordingDraws();
        await using var fixture = new LearningFixture(useArchive: true, configure: services =>
        {
            services.AddSingleton(new PvfContentOptions { ArchivePath = ContentArchive.Path });
            services.AddSingleton<TimeProvider>(clock);
            services.AddSingleton<IIndependentDropRuleService>(draws);
        });
        await fixture.SeedAsync();
        var leader = fixture.Session;
        var peer = fixture.EnterWorld(2, 72, "ancient-gate-peer");
        var runs = fixture.Services.DungeonRuns();
        var quotas = fixture.Services.GetRequiredService<IUsageQuotaDomainService>();
        var previousDay = UsageQuotaKey.AncientGate(new(2026, 11, 30));
        var newDay = UsageQuotaKey.AncientGate(new(2026, 12, 1));
        var firstRun = await Enter(33, [leader]);
        var first = Request(firstRun, [leader]);

        await Settle(first, commit: false);
        Assert.Null(await quotas.ReadAsync(leader.CharacterId, previousDay, default));
        Assert.False(runs.Find(leader.CharacterId)!.CurrentCellState.FindActor(1)!.IsDead);

        // A miss still spends the attempt, but a duplicate report does not draw again.
        var committed = await Settle(first);
        Assert.NotNull(committed.Death?.Change);
        Assert.DoesNotContain(committed.Death!.Change!.AddedGroundItems, item => item.ItemId == Equipment);
        Assert.Equal(1, (await quotas.ReadAsync(leader.CharacterId, previousDay, default))?.UsedCount);
        Assert.Null((await Settle(first)).Death);
        Assert.Equal(new[] { (leader.CharacterId, 0), (leader.CharacterId, 0) }, draws.Rounds);
        await End(firstRun);

        // A soul encounter on the same game day draws only for the teammate who has not met the guardian.
        var mixedRun = await Enter(200, [leader, peer], independentMultiplier: 3);
        var mixed = (await Settle(Request(mixedRun, [leader, peer]))).Death!.Change!;
        var mixedDrops = mixed.AddedGroundItems.Where(item => item.ItemId == Equipment).ToArray();
        Assert.Equal(3, mixedDrops.Length);
        Assert.All(mixedDrops, item => Assert.Equal(peer.CharacterId, item.OwnerCharacterId));
        Assert.Equal(1, (await quotas.ReadAsync(peer.CharacterId, previousDay, default))?.UsedCount);
        await End(mixedRun);

        clock.Now = clock.Now.AddMinutes(1);
        var resetRun = await Enter(200, [leader, peer], independentMultiplier: 2);
        var reset = (await Settle(Request(resetRun, [leader, peer]))).Death!.Change!;
        Assert.Equal(new[] { leader.CharacterId, leader.CharacterId, peer.CharacterId, peer.CharacterId }, reset.AddedGroundItems
            .Where(item => item.ItemId == Equipment).Select(item => item.OwnerCharacterId!.Value));
        Assert.Equal(1, (await quotas.ReadAsync(leader.CharacterId, newDay, default))?.UsedCount);
        Assert.Equal(1, (await quotas.ReadAsync(peer.CharacterId, newDay, default))?.UsedCount);
        Assert.Equal(new[]
        {
            (leader.CharacterId, 0), (leader.CharacterId, 0),
            (peer.CharacterId, 1), (peer.CharacterId, 257), (peer.CharacterId, 513),
            (leader.CharacterId, 0), (leader.CharacterId, 256), (peer.CharacterId, 1), (peer.CharacterId, 257),
        }, draws.Rounds);

        Task<DungeonRunState> Enter(int dungeonId, SelectedSessionIdentity[] participants, int independentMultiplier = 1) => TestGameplay.RunAsync(fixture.Services, async () =>
        {
            var soul = dungeonId == 200;
            var map = soul ? 55810 : 55809;
            var code = soul ? 59275 : 59272;
            var room = new MazeCell(0, 0);
            var layout = new DungeonLayout(dungeonId, 0, 2, 1, room, new MazeCell(1, 0), map, 1,
                new Dictionary<MazeCell, DungeonCellDefinition> { [room] = DungeonCellDefinition.Fixed(map) })
                { Mode = new DungeonRunMode.AncientGate(new(soul ? 5047 : 5040, map, code)) };
            var members = participants.Select((session, slot) =>
                new DungeonRunParticipant(session.AccountId, session.CharacterId, checked((byte)slot), slot == 0)).ToArray();
            var party = fixture.Services.GetRequiredService<IPartyService>();
            if (members.Length > 1 && party.KeyOf(leader.CharacterId).Kind != Dfo.Server.Data.Parties.PartyKeyKind.Real)
                TestParties.Form(party, members);
            await using var tx = fixture.Scope.Begin();
            var run = runs.PreparePartyEntry(members, layout, DungeonDifficulty.Tier2,
                new(room, map, 1, [new(1, new(code, 85, 3), false, false, [])], [])
                {
                    DrawMultipliers = new(new Dictionary<DropDrawEntry, int>
                    {
                        [DropDrawEntry.IndependentMonster] = independentMultiplier,
                        [DropDrawEntry.World] = 7,
                    }),
                },
                DungeonRunId.New(), clock.Now).Run;
            await tx.CommitAsync(default);
            return run;
        });

        static MonsterDeathSettlementRequest Request(DungeonRunState run, SelectedSessionIdentity[] parties) =>
            new(parties[0], parties, run.RunId, run.RoomVersion, 1);

        Task End(DungeonRunState run) => TestGameplay.RunAsync(fixture.Services, async () =>
        {
            await using var tx = fixture.Scope.Begin();
            await runs.EndRunAsync(run.RunId);
            await tx.CommitAsync(default);
        });

        Task<MonsterDeathSettlementResult> Settle(MonsterDeathSettlementRequest request, bool commit = true) =>
            TestGameplay.RunAsync(fixture.Services, async () =>
            {
                await using var tx = fixture.Scope.Begin();
                var result = await TestEffectFootprints.Run(request.Participants, cap =>
                    fixture.Services.GetRequiredService<IMonsterDeathDomainService>().SettleAsync(request, cap, default));
                if (commit) await tx.CommitAsync(default);
                return result;
            });
    }

    private sealed class RecordingDraws : IIndependentDropRuleService
    {
        public List<(CharacterId Character, int Round)> Rounds { get; } = [];
        public int Initialize() => 2;
        public bool Covers(MonsterDropRequest request) => request.MonsterCode is 59272 or 59275;

        public IReadOnlyList<RolledDrop> Draw(MonsterDropRequest request, int playerLevel, int growthBonusPercent)
        {
            Assert.True(Covers(request));
            Assert.Single(request.Context.Participants);
            Assert.Equal(DropDrawEntry.IndependentMonster, request.Draw.Entry);
            Rounds.Add((request.CharacterId, request.Draw.Round));
            return request.MonsterCode == 59272 ? [] : [new(Equipment, 1, DropRarity.Unique, DropItemKind.Equipment)];
        }
    }

    private sealed class GateClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 1, 5, 59, 0, TimeSpan.FromHours(8));
        public override DateTimeOffset GetUtcNow() => Now.ToUniversalTime();
    }
}
