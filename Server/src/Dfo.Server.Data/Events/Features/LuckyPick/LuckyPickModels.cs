namespace Dfo.Server.Data.Events;

public static class LuckyPickActivity
{
    public const int EventId = 129;
}

public sealed record LuckyPickDay(bool LoggedIn, int RecommendedClears);

public sealed record LuckyPickCell(ushort Key, int ItemId);

public sealed record LuckyPickBoard(int Remaining, IReadOnlyList<LuckyPickCell> Revealed);

public sealed record LuckyPickDraw(LuckyPickBoard? Board, LuckyPickCell? Revealed, bool Awarded);

public sealed record LuckyPickDrawRecord(LuckyPickCell Cell, DateOnly Day, int Ordinal, int MissesAfter);
