namespace Dfo.Server.Data.Events;

public sealed record AttendanceReward(int AttendanceNo, int ItemId, int Count);
public sealed record AttendanceRewardView(int AttendanceNo, int ItemId, string? ItemName, int Count);
public sealed record WeeklyAttendanceDefinition(string SourcePath, int RequiredClears, int BonusClears, int TotalWeeks,
    AttendanceReward[] WeeklyRewards, AttendanceReward[] CumulativeRewards);
public sealed record WeeklyAttendanceSettings(int EventId, long Revision, string SeasonId, string SourcePath,
    bool Available, string? UnavailableReason, int? RequiredClears, int? TotalWeeks,
    AttendanceRewardView[] WeeklyRewards, AttendanceRewardView[] CumulativeRewards);
public sealed record AttendanceProgress(int Count, int Clears, bool Claimed, int[] ClaimedAttendance);
public sealed record WeeklyAttendanceState(bool Active, int AttendanceCount, int RecommendedClears, int CurrentAttendanceNo,
    bool CanClaim, int[] ClaimedAttendance)
{
    public static WeeklyAttendanceState Empty { get; } = new(false, 0, 0, 0, false, []);
}
public sealed record AttendanceClaimResult(bool Succeeded, WeeklyAttendanceState State);
