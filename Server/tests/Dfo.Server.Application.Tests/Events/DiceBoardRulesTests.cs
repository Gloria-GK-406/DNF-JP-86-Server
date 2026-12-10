using Dfo.Server.Application.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Tests.Events;

[Trait("Category", "Unit")]
public sealed class DiceBoardRulesTests
{
    [Theory]
    [InlineData(0, 1, 2, 3, 0, DiceBoardTile.Gold, 100, false)]
    [InlineData(8, 1, 1, 10, 0, DiceBoardTile.Ordinary, 0, true)]
    [InlineData(0, 1, 5, 6, 0, DiceBoardTile.Ordinary, 0, false)]
    [InlineData(26, 1, 1, 0, 1, DiceBoardTile.Start, 1000, true)]
    [InlineData(27, 1, 3, 3, 1, DiceBoardTile.Gold, 1100, false)]
    public void Normal_rolls_resolve_each_tile_and_each_crossed_start_once(int position, int first, int second,
        int finalPosition, int laps, DiceBoardTile tile, int gold, bool extraRoll)
    {
        var progress = new DiceBoardProgress(1, position, 0, 0, 0, null);
        var (next, result) = DiceBoardDomainService.Advance(progress, "session", DiceBoardRewards.Default, first, second);

        Assert.Equal((finalPosition, laps, 1, 1L), (next.Position, next.Laps, next.UsedRolls, next.Turn));
        Assert.Equal(extraRoll ? "session" : null, next.BonusSession);
        Assert.Equal(new DiceBoardRoll(first, second, tile, laps == 1, gold), result);
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public void Landing_on_roll_again_returns_one_chance_even_after_the_last_daily_roll(bool usingBonus, int usedRolls)
    {
        var progress = new DiceBoardProgress(1, 0, 0, 1, 0, usingBonus ? "session" : null);
        var (next, result) = DiceBoardDomainService.Advance(progress, "session", DiceBoardRewards.Default, 3, 4);

        Assert.Equal((7, usedRolls, 1L), (next.Position, next.UsedRolls, next.Turn));
        Assert.Null(next.BonusSession);
        Assert.Equal(0, result.MailedGold);
    }

    [Fact]
    public void Bonus_roll_does_not_consume_the_regular_allowance_or_generate_another_bonus()
    {
        var progress = new DiceBoardProgress(1, 0, 0, 8, 4, "session");
        var (next, result) = DiceBoardDomainService.Advance(progress, "session", DiceBoardRewards.Default, 3, 3);
        Assert.Equal(DiceBoardTile.Ordinary, result.Tile);
        Assert.Equal(8, next.UsedRolls);
        Assert.Equal(5, next.Turn);
        Assert.Null(next.BonusSession);
    }
}
