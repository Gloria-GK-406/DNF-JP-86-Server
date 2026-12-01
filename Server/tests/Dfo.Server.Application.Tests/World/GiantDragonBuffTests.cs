using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;
using Dfo.Server.Testing;

namespace Dfo.Server.Application.Tests.World;

public sealed partial class GiantDragonDungeonTests
{
    [Theory]
    [InlineData(3200, 110, true, 13, 4)]
    [InlineData(3200, 111, true, 18, 4)]
    [InlineData(3201, 112, true, 9, 8)]
    [InlineData(3201, 113, true, 9, 12)]
    [InlineData(3202, 114, true, 9, 4)]
    [InlineData(3202, 115, true, 9, 4)]
    [InlineData(3202, 110, false, 9, 4)]
    [Trait("Category", "Unit")]
    public void Giant_dragon_buff_is_shared_only_with_remaining_members_and_consumed_once(
        int target, int card, bool active, int crystals, int breath)
    {
        TestGameplay.Run(() =>
        {
            var clock = new DragonRewardClock();
            var runs = TestParties.Runs(clock: clock, giantDragons: new GiantDragonRuleService(null!, null!, new(), null!));
            DungeonRunParticipant[] members = [new(new(1), new(1), 0, true), new(new(2), new(2), 1, false),
                new(new(3), new(3), 2, false)];
            TestParties.EnsureEntryParty(runs, members);
            var cell = new MazeCell(0, 0);
            var layout = new DungeonLayout(3200, 0, 1, 1, cell, cell, 38119, 1,
                new Dictionary<MazeCell, DungeonCellDefinition> { [cell] = DungeonCellDefinition.Fixed(38119) })
                { Mode = new DungeonRunMode.GiantDragon(RewardPlan) { ClearCards = [new(card, 100)] } };
            var seed = new DungeonCellSeed(cell, 38119, 1,
                [new(1, new(69037, 1, 3), false, false,
                    [new(3326, 4, DropRarity.Rare, DropItemKind.Stackable),
                     new(3326, 2, DropRarity.Rare, DropItemKind.Stackable, OwnerCharacterId: new(1))])], []);
            var first = runs.PreparePartyEntry(members, layout, DungeonDifficulty.Adventure, seed,
                DungeonRunId.New(), clock.Now).Run;
            TestParties.Leave(runs, members[2].CharacterId);
            Assert.True(runs.End(members[2].CharacterId, first.RunId));
            Assert.NotNull(runs.CommitActorDeathChange(runs.TryClaimActorDeath(new(1), 1)!));
            Assert.NotNull(runs.TryOpenClear(new(1), first.RunId, first.RoomVersion));
            Assert.Null(runs.TryOpenClear(new(2), first.RunId, first.RoomVersion));
            Assert.Equal(card, Assert.IsType<DungeonRunModeState.GiantDragon>(runs.Find(new CharacterId(1))!.ModeState).ClearCardId);
            Assert.Equal(card, Assert.IsType<DungeonRunModeState.GiantDragon>(runs.Find(new CharacterId(2))!.ModeState).ClearCardId);

            var nextLayout = layout with { DungeonId = target };
            var preview = runs.WithGiantDragonCards(members, nextLayout);
            Assert.Equal(2, preview.GiantDragonCardsAtEntry.Count);
            Assert.Equal(new GiantDragonEntryCard(card, active), preview.GiantDragonCardsAtEntry[new(1)]);
            Assert.Equal(new GiantDragonEntryCard(card, active), preview.GiantDragonCardsAtEntry[new(2)]);
            Assert.False(preview.GiantDragonCardsAtEntry.ContainsKey(new(3)));
            // Building a layout does not consume. The abandoned prepared entry also restores the card.
            DungeonRunParticipant[] remaining = members[..2];
            Assert.Equal(2, runs.WithGiantDragonCards(remaining, nextLayout).GiantDragonCardsAtEntry.Count);
            TestParties.EnsureEntryParty(runs, remaining);
            var rejected = runs.PreparePartyEntry(remaining, preview, DungeonDifficulty.Adventure, seed,
                DungeonRunId.New(), clock.Now);
            Assert.True(runs.TryAbortEntry(rejected.Run.RunId, rejected.Revision, rejected.Recipients));
            var second = runs.WithGiantDragonCards(remaining, nextLayout);
            Assert.Equal(2, second.GiantDragonCardsAtEntry.Count);
            runs.PreparePartyEntry(remaining, second, DungeonDifficulty.Adventure, seed, DungeonRunId.New(), clock.Now);
            Assert.Empty(runs.WithGiantDragonCards(remaining, nextLayout).GiantDragonCardsAtEntry);

            var death = runs.CommitActorDeathChange(runs.TryClaimActorDeath(new(1), 1)!)!;
            Assert.Equal(crystals, death.AddedGroundItems.Where(x => x.ItemId == 10094602).Sum(x => x.Count));
            Assert.Equal(breath, Assert.Single(death.AddedGroundItems, x => x.ItemId == 3326 && x.OwnerCharacterId is null).Count);
            Assert.Equal(2, Assert.Single(death.AddedGroundItems, x => x.ItemId == 3326 && x.OwnerCharacterId is not null).Count);
        });
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task Giant_dragon_buff_expiry_for_tower_entry_commits_or_rolls_back_with_admission()
    {
        await TestGameplay.RunAsync(async () =>
        {
            var clock = new DragonRewardClock();
            var scope = TestRequired.TransactionScope();
            var runs = TestParties.Runs(transactions: scope, clock: clock,
                giantDragons: new GiantDragonRuleService(null!, null!, new(), null!));
            var character = new CharacterId(1);
            DungeonRunParticipant[] members = [new(new(1), character, 0, true)];
            var cell = new MazeCell(0, 0);
            var layout = new DungeonLayout(3200, 0, 1, 1, cell, cell, 38119, 1,
                new Dictionary<MazeCell, DungeonCellDefinition> { [cell] = DungeonCellDefinition.Fixed(38119) })
                { Mode = new DungeonRunMode.GiantDragon(RewardPlan) { ClearCards = [new(110, 100)] } };
            var seed = new DungeonCellSeed(cell, 38119, 1, [new(1, new(69037, 1, 3), false, false, [])], []);
            var run = runs.PreparePartyEntry(members, layout, DungeonDifficulty.Adventure, seed,
                DungeonRunId.New(), clock.Now).Run;
            Assert.NotNull(runs.CommitActorDeathChange(runs.TryClaimActorDeath(character, 1)!));
            Assert.NotNull(runs.TryOpenClear(character, run.RunId, run.RoomVersion));
            Assert.True(runs.End(character, run.RunId));

            await using (scope.Begin())
                Assert.Equal(110, runs.StageGiantDragonCardExpiry([character])[character]);
            Assert.Equal(new GiantDragonEntryCard(110, true),
                runs.WithGiantDragonCards(members, layout).GiantDragonCardsAtEntry[character]);

            await using (var transaction = scope.Begin())
            {
                Assert.Equal(110, runs.StageGiantDragonCardExpiry([character])[character]);
                await transaction.CommitAsync(default);
            }
            Assert.Empty(runs.WithGiantDragonCards(members, layout).GiantDragonCardsAtEntry);
        });
    }
}
