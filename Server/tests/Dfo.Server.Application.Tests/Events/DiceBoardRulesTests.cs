using Dfo.Server.Application.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Tests.Events;

[Trait("Category", "Unit")]
public sealed class DiceBoardRulesTests
{
    [Theory]
    [InlineData(0, 2, false)]
    [InlineData(29, 2, false)]
    [InlineData(30, 4, false)]
    [InlineData(60, 6, false)]
    [InlineData(89, 6, false)]
    [InlineData(90, 8, true)]
    [InlineData(150, 8, true)]
    public void Fatigue_adds_two_rolls_per_threshold_up_to_the_daily_cap(long consumed, int allowance, bool capped)
    {
        var rules = new DiceBoardRuleService();
        Assert.Equal(allowance, rules.Allowance(consumed));
        Assert.Equal(capped, rules.HasEarnedAllFatigueRolls(consumed));
    }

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
        var (next, result) = DiceBoardRuleService.ResolveRoll(progress, "session", null, first, second);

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
        var (next, result) = DiceBoardRuleService.ResolveRoll(progress, "session", null, 3, 4);

        Assert.Equal((7, usedRolls, 1L), (next.Position, next.UsedRolls, next.Turn));
        Assert.Null(next.BonusSession);
        Assert.Equal(0, result.MailedGold);
    }

    [Theory]
    [InlineData(0, 1, 0)]
    [InlineData(8, 1, 0)]
    [InlineData(24, 5, 1)]
    public void Kakun_jumps_from_the_dice_landing_and_the_next_roll_starts_at_the_flower_shop(int origin, int second, int laps)
    {
        var progress = new DiceBoardProgress(1, origin, 0, 0, 0, null);
        var (jumped, roll) = DiceBoardRuleService.ResolveRoll(progress, "session", null, 3, second);

        Assert.Equal((21, laps, 1, 1L), (jumped.Position, jumped.Laps, jumped.UsedRolls, jumped.Turn));
        Assert.Equal(laps > 0, roll.CompletedLap);
        Assert.Equal(laps * 1_000, roll.MailedGold);

        var (next, _) = DiceBoardRuleService.ResolveRoll(jumped, "session", null, 2, 5);
        Assert.Equal((0, laps + 1, 2, 2L), (next.Position, next.Laps, next.UsedRolls, next.Turn));
    }

    [Fact]
    public void Bonus_roll_does_not_consume_the_regular_allowance_or_generate_another_bonus()
    {
        var progress = new DiceBoardProgress(1, 0, 0, 8, 4, "session");
        var (next, result) = DiceBoardRuleService.ResolveRoll(progress, "session", null, 3, 3);
        Assert.Equal(DiceBoardTile.Ordinary, result.Tile);
        Assert.Equal(8, next.UsedRolls);
        Assert.Equal(5, next.Turn);
        Assert.Null(next.BonusSession);
    }
}
