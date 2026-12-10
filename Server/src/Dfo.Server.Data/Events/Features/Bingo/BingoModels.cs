namespace Dfo.Server.Data.Events;

public enum BingoAction { Show, Open, Claim, Help }

public enum BingoStatus { Ready, Closed, Opened, NoCube, EmptyBand, Claimed, NotEarned, AlreadyClaimed, Help, NativeBoard }

public sealed record BingoProgress(byte[] Board, int Marks, int ClaimedStages, int Day, int Earned, int Cubes);

public sealed record BingoView(BingoProgress Progress, int Lines, int DailyLimit, int GoldPerLine);

public sealed record BingoResult(BingoStatus Status, BingoView? View = null, int Number = 0);
