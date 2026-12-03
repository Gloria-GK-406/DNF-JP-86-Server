using Dfo.Server.Application.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Tests.Events;

[Trait("Category", "Unit")]
public sealed class DiceBoardRulesTests
{
    [Theory]
    [InlineData(0, 1, 2, 3, 0, DiceBoardTile.Gold, 100, false)]
    [InlineData(8, 1, 1, 9, 0, DiceBoardTile.StepBack, 0, true)]
    [InlineData(0, 1, 5, 6, 0, DiceBoardTile.ExtraRoll, 0, true)]
    [InlineData(10, 1, 1, 0, 1, DiceBoardTile.Start, 1000, true)]
    [InlineData(11, 1, 3, 3, 1, DiceBoardTile.Gold, 1100, false)]
    public void Normal_rolls_resolve_each_tile_and_each_crossed_start_once(int position, int first, int second,
        int finalPosition, int laps, DiceBoardTile tile, int gold, bool extraRoll)
    {
        var progress = new DiceBoardProgress(1, position, 0, 0, 0, null);
        var (next, result) = DiceBoardDomainService.Advance(progress, "session", DiceBoardRewards.Default, first, second);

        Assert.Equal((finalPosition, laps, 1, 1L), (next.Position, next.Laps, next.UsedRolls, next.Turn));
        Assert.Equal(extraRoll ? "session" : null, next.BonusSession);
        Assert.Equal(new DiceBoardRoll(first, second, tile, laps == 1, gold), result);
    }

    [Fact]
    public void Bonus_roll_does_not_consume_the_regular_allowance_or_generate_another_bonus()
    {
        var progress = new DiceBoardProgress(1, 0, 0, 8, 4, "session");
        var (next, result) = DiceBoardDomainService.Advance(progress, "session", DiceBoardRewards.Default, 3, 3);
        Assert.Equal(DiceBoardTile.ExtraRoll, result.Tile);
        Assert.Equal(8, next.UsedRolls);
        Assert.Equal(5, next.Turn);
        Assert.Null(next.BonusSession);
    }
}
