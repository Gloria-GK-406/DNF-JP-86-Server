using System.Buffers.Binary;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.GroundPickup;

namespace Dfo.Server.Protocol.Tests.Game.GroundPickup;

[Trait("Category", "Unit")]
public sealed class EpicLootTests
{
    private static readonly DungeonGroundItem SharedEpic = new(19, 114000088, 1, 30, true,
        DungeonGroundItemSource.FromActor(3), DropRarity.Epic, DropItemKind.Equipment);
    private static readonly SelectedSessionIdentity Alice = new(new(1), new(1), new("alice"), 1, 1, 10010);
    private static readonly SelectedSessionIdentity Bob = new(new(2), new(2), new("bob"), 1, 2, 10010);

    [Fact]
    public void Only_shared_epic_equipment_from_actor_death_uses_the_ballot()
    {
        var ballots = new EpicLootDomainService(TimeProvider.System, new());
        Assert.Equal(EpicLootOpeningStatus.Opened, Open(SharedEpic));
        Assert.Equal(EpicLootOpeningStatus.OrdinaryPickup, Open(SharedEpic with { OwnerCharacterId = Alice.CharacterId }));
        Assert.Equal(EpicLootOpeningStatus.OrdinaryPickup, Open(SharedEpic with { IsEquipment = false }));
        Assert.Equal(EpicLootOpeningStatus.OrdinaryPickup, Open(SharedEpic with { Rarity = DropRarity.Chronicle }));
        Assert.Equal(EpicLootOpeningStatus.OrdinaryPickup, Open(SharedEpic with { Source = DungeonGroundItemSource.FromPlayer() }));

        EpicLootOpeningStatus Open(DungeonGroundItem item) =>
            ballots.TryOpen(Run(item), Alice, item.Number, [Alice, Bob]).Status;
    }

    [Fact]
    public void Final_rolls_have_one_highest_bidders_cannot_replace_votes()
    {
        var ballots = new EpicLootDomainService(TimeProvider.System, new());
        var run = Run(SharedEpic);
        Assert.Equal(EpicLootOpeningStatus.Opened, ballots.TryOpen(run, Alice, SharedEpic.Number, [Alice, Bob]).Status);
        Assert.False(ballots.Choose(run, Alice with { ConnectionGeneration = 2 }, need: false, [Alice, Bob]).Accepted);
        var first = ballots.Choose(run, Alice, need: true, [Alice, Bob]);
        Assert.True(first.Accepted);
        Assert.Null(first.Settlement);
        Assert.False(ballots.Choose(run, Alice, need: false, [Alice, Bob]).Accepted);
        var second = ballots.Choose(run, Bob, need: true, [Alice, Bob]);
        Assert.True(second.Accepted);

        var settlement = Assert.IsType<EpicLootSettlement>(second.Settlement);
        var rolls = settlement.Rolls;
        Assert.Equal(new[] { Alice, Bob }, rolls.Select(roll => roll.Member));
        Assert.All(rolls, roll => Assert.InRange(roll.Points, 1, 100));
        Assert.NotEqual(rolls[0].Points, rolls[1].Points);
        Assert.Equal(rolls.MaxBy(roll => roll.Points)!.Member, settlement.Winner!.Member);
        Assert.False(ballots.Choose(run, Bob, need: true, [Alice, Bob]).Accepted);
    }

    [Fact]
    public void Highest_tie_redraws_before_publishing_points()
    {
        // Seed 79 produces a tied 100/100 before the final draw.
        var draw = new EpicLootRuleService().Draw(2, seed: 79);
        Assert.Equal(new[] { 99, 43 }, draw.Points);
        Assert.Equal(0, draw.WinnerIndex);
    }

    [Fact]
    public void Deadline_awards_to_the_sole_bidder_but_departure_cancels()
    {
        var time = new VoteClock();
        var ballots = new EpicLootDomainService(time, new());
        var run = Run(SharedEpic);
        Assert.Equal(EpicLootOpeningStatus.Opened, ballots.TryOpen(run, Alice, SharedEpic.Number, [Alice, Bob]).Status);
        Assert.True(ballots.Choose(run, Alice, need: true, [Alice, Bob]).Accepted);
        time.Now += TimeSpan.FromSeconds(34);
        Assert.Null(ballots.Advance(run.RunId, run, [Alice, Bob]));
        time.Now += TimeSpan.FromSeconds(1);
        var timedOut = Assert.IsType<EpicLootSettlement>(ballots.Advance(run.RunId, run, [Alice, Bob]));
        Assert.Equal(Alice, timedOut.Winner!.Member);
        Assert.Empty(timedOut.Rolls);

        Assert.Equal(EpicLootOpeningStatus.Opened, ballots.TryOpen(run, Alice, SharedEpic.Number, [Alice, Bob]).Status);
        Assert.True(ballots.Choose(run, Alice, need: true, [Alice, Bob]).Accepted);
        var cancelled = Assert.IsType<EpicLootSettlement>(ballots.Advance(run.RunId, run, [Alice]));
        Assert.True(cancelled.Cancelled);
        Assert.Null(cancelled.Winner);
        Assert.Equal(Alice, Assert.Single(cancelled.Members));
    }

    private static DungeonRunState Run(DungeonGroundItem item)
    {
        var cell = new MazeCell(0, 0);
        var layout = new DungeonLayout(144, 0, 1, 1, cell, cell, 1, 1,
            new Dictionary<MazeCell, DungeonCellDefinition> { [cell] = DungeonCellDefinition.Fixed(1) });
        return new(layout, cell, 1, new HashSet<MazeCell> { cell }, DateTimeOffset.UnixEpoch,
            RunId: DungeonRunId.New(), RoomVersion: 1,
            Participants: [new(Alice.AccountId, Alice.CharacterId, 0, true), new(Bob.AccountId, Bob.CharacterId, 1, false)],
            ReadyParticipants: new HashSet<Dfo.Server.Data.Characters.CharacterId> { Alice.CharacterId, Bob.CharacterId },
            CurrentCellState: new(cell, 1, 0, 1, [], [item]));
    }

    private sealed class VoteClock : TimeProvider
    {
        internal DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public void Success_and_failure_use_the_a21_result_shapes()
    {
        var encoder = new EpicLootResultEncoder();
        var success = Assert.Single(encoder.Encode(new EpicLootResult(true, 1, 19, 13)));
        var failure = Assert.Single(encoder.Encode(new EpicLootResult(false, 1, 19)));
        Assert.Equal((ushort)0x011D, BinaryPrimitives.ReadUInt16LittleEndian(success.AsSpan(1)));
        Assert.Equal(new byte[] { 1, 1, 19, 0, 0, 0, 0, 13, 0 }, success[15..]);
        Assert.Equal(new byte[] { 0, 1, 19, 0, 0, 0 }, failure[15..]);
    }
}
