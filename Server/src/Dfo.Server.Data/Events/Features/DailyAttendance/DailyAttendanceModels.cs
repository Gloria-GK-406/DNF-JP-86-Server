namespace Dfo.Server.Data.Events;

public sealed record DailyAttendanceDefinition(AttendanceReward[] DailyRewards, AttendanceReward[] CumulativeRewards);

public enum DailyAttendanceRewardState : uint
{
    Locked,
    Available,
    Claimed,
}

public sealed record DailyAttendanceState(int AttendedDays, int RecommendedClears,
    DailyAttendanceRewardState[] CumulativeRewards);
