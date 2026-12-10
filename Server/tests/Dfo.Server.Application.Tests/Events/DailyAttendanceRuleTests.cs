using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Tests.Events;

[Trait("Category", "Unit")]
public sealed class DailyAttendanceRuleTests
{
    private static readonly DailyAttendanceRule Rule = new(
        [.. Enumerable.Range(0, 28).Select(index => new AttendanceReward(index, 3, index + 1))],
        [new(5, 5, 1), new(15, 15, 1), new(20, 20, 1)]);

    [Fact]
    public void Second_clear_selects_the_next_daily_reward_and_a_later_run_is_still_deduplicated()
    {
        var current = new DailyAttendanceProgress(4, 0, false, 0);
        Assert.Equal(new DailyAttendanceClearDecision(true, new(1, null)), Rule.OnClear(current));
        Assert.Equal(new DailyAttendanceClearDecision(true, new(2, new(4, 3, 5))),
            Rule.OnClear(current with { RecommendedClears = 1 }));
        Assert.Equal(new DailyAttendanceClearDecision(true, null),
            Rule.OnClear(current with { AttendedToday = true, RecommendedClears = 2 }));
        Assert.Equal(default, Rule.OnClear(current with { AttendedDays = 28 }));
    }

    [Fact]
    public void Projection_and_claim_share_unlock_thresholds_and_choose_the_first_unclaimed_stage()
    {
        var current = new DailyAttendanceProgress(14, 2, true, 0b001);
        Assert.Null(Rule.NextClaim(current));
        Assert.Equal([DailyAttendanceRewardState.Claimed, DailyAttendanceRewardState.Locked, DailyAttendanceRewardState.Locked],
            Rule.Project(current).CumulativeRewards);

        current = current with { AttendedDays = 20 };
        Assert.Equal(new DailyAttendanceClaim(1, new(15, 15, 1)), Rule.NextClaim(current));
        Assert.Equal([DailyAttendanceRewardState.Claimed, DailyAttendanceRewardState.Available, DailyAttendanceRewardState.Available],
            Rule.Project(current).CumulativeRewards);
        Assert.Equal(new DailyAttendanceClaim(2, new(20, 20, 1)), Rule.NextClaim(current with { ClaimedStages = 0b011 }));
        Assert.Null(Rule.NextClaim(current with { ClaimedStages = 0b111 }));
    }
}
