using System.Buffers.Binary;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.GroundPickup;

namespace Dfo.Server.Protocol.Tests.Game.GroundPickup;

public sealed class EpicLootTests
{
    private static readonly DungeonGroundItem SharedEpic = new(19, 114000088, 1, 30, true,
        DungeonGroundItemSource.FromActor(3), DropRarity.Epic, DropItemKind.Equipment);
    private static readonly SelectedSessionIdentity Alice = new(new(1), new(1), new("alice"), 1, 1, 10010);
    private static readonly SelectedSessionIdentity Bob = new(new(2), new(2), new("bob"), 1, 2, 10010);

    [Fact]
    public void Only_shared_epic_equipment_from_actor_death_uses_the_ballot()
    {
        Assert.True(EpicLootBallots.CanRoute(SharedEpic));
        Assert.False(EpicLootBallots.CanRoute(SharedEpic with { OwnerCharacterId = Alice.CharacterId }));
        Assert.False(EpicLootBallots.CanRoute(SharedEpic with { IsEquipment = false }));
        Assert.False(EpicLootBallots.CanRoute(SharedEpic with { Rarity = DropRarity.Chronicle }));
        Assert.False(EpicLootBallots.CanRoute(SharedEpic with { Source = DungeonGroundItemSource.FromPlayer() }));
    }

    [Fact]
    public void Final_rolls_have_one_highest_bidders_cannot_replace_votes()
    {
        var ballot = new EpicLootBallots.Ballot(default, 1, SharedEpic, [Alice, Bob], DateTimeOffset.UnixEpoch);
        Assert.False(ballot.TryVote(Alice with { ConnectionGeneration = 2 }, need: true));
        Assert.True(ballot.TryVote(Alice, need: true));
        Assert.False(ballot.TryVote(Alice, need: false));
        Assert.False(ballot.Complete);
        Assert.Equal(Alice, Assert.Single(ballot.Draw()).Member);
        Assert.True(ballot.TryVote(Bob, need: true));
        Assert.True(ballot.Complete);

        var rolls = ballot.Draw();
        Assert.Equal(new[] { Alice, Bob }, rolls.Select(roll => roll.Member));
        Assert.All(rolls, roll => Assert.InRange(roll.Points, 1, 100));
        Assert.NotEqual(rolls[0].Points, rolls[1].Points);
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
