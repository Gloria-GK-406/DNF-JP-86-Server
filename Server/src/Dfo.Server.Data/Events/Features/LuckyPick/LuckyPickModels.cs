namespace Dfo.Server.Data.Events;

public static class LuckyPickActivity
{
    public const int EventId = 129;
    public const int ClearsPerChance = 2;
    public const int DailyDungeonChanceCap = 10;
    public const int MaximumRecommendedClears = ClearsPerChance * DailyDungeonChanceCap;
}

public sealed record LuckyPickDay(bool LoggedIn, int RecommendedClears);

public sealed record LuckyPickCell(ushort Key, int ItemId);

public sealed record LuckyPickRecommendedProgress(int Clears, bool Complete);

public sealed record LuckyPickBoard(int Remaining, IReadOnlyList<LuckyPickCell> Revealed,
    LuckyPickRecommendedProgress? RecommendedProgress = null);

public sealed record LuckyPickDraw(LuckyPickBoard? Board, LuckyPickCell? Revealed, bool Awarded);

public sealed record LuckyPickDrawRecord(LuckyPickCell Cell, DateOnly Day, int Ordinal, int MissesAfter);
