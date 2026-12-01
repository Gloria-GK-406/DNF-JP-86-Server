using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Parties;
using Dfo.Server.Application.Tests.Characters;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Parties;
using Dfo.Server.Data.World;
using Dfo.Server.Infrastructure.Content;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Tests.World;

public sealed class AncientGateContentTests
{
    [SkippableFact]
    public async Task Every_live_ancient_entrance_resolves_its_gate_variant_at_100()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        await using var fixture = new LearningFixture(useArchive: true,
            configure: services => services.AddSingleton(new PvfContentOptions { ArchivePath = ContentArchive.Path }));
        await TestGameplay.RunAsync(fixture.Services, async () =>
        {
            var layouts = fixture.Services.GetRequiredService<IDungeonStructureRuleService>();
            var actors = fixture.Services.GetRequiredService<IDungeonRoomActorSource>();
            var parties = fixture.Services.GetRequiredService<IPartyService>();
            var interest = fixture.Services.GetRequiredService<IPartyAncientGateInterestDomainService>();
            var rules = fixture.Services.GetRequiredService<IAncientGateRuleService>();
            var entries = fixture.Services.GetRequiredService<AncientGateEntryDomainService>();
            var leader = new DungeonRunParticipant(new(1), new(71), 0, true);
            Assert.True(parties.CreateOrUpdateSettings(new(leader.AccountId, leader.CharacterId, 71, null),
                new PartyModeRuleService().DefaultSettings, PartyTitle.Empty).Succeeded);
            var key = parties.KeyOf(leader.CharacterId);
            Assert.Equal(100m, interest.Add(key, 105m));
            var facts = DungeonEntryFacts.None with { Difficulty = DungeonDifficulty.Tier2 };

            int[] ordinaryIds = [33, 1500, 1501, 1502, 1504, 1506, 1507];
            (byte X, byte Y)[] gateCells = [(2, 0), (3, 0), (2, 0), (3, 1), (2, 1), (2, 1), (3, 0)];
            for (var index = 0; index < ordinaryIds.Length; index++)
            {
                foreach (var soul in new[] { false, true })
                {
                    var dungeonId = soul ? 200 + index : ordinaryIds[index];
                    var ordinary = await layouts.ResolveAsync(dungeonId, facts, 73, default);
                    Assert.NotNull(ordinary);
                    var (layout, encounterParty) = await entries.TrySelectVariantAsync(ordinary, facts, [leader], seed: 73, default);
                    Assert.Equal(key, encounterParty);
                    Assert.Equal(dungeonId, layout.DungeonId);
                    Assert.IsType<DungeonRunMode.AncientGate>(layout.Mode);
                    Assert.Equal(ordinary.Mode.Capabilities, layout.Mode.Capabilities);
                    Assert.Equal(5040 + index + (soul ? 7 : 0), layout.ContentDungeonId);

                    var (x, y) = gateCells[index];
                    var room = Assert.Single(layout.Cells[new(x, y)].MapCandidates);
                    Assert.Equal(55809 + 2 * index + (soul ? 1 : 0), room);
                    var guardian = soul ? 59275 : 59272;
                    Assert.Contains(await actors.GetAsync(room, default), actor => actor.Code == guardian);
                    Assert.True(rules.IsGuardian(layout, room, guardian));
                    Assert.False(rules.IsGuardian(ordinary, room, guardian));
                    Assert.False(rules.IsGuardian(layout, room + 1, guardian));
                    Assert.False(rules.IsGuardian(layout with { IsPractice = true }, room, guardian));
                }
            }
        });
    }
}
