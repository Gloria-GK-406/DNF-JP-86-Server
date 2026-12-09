namespace Dfo.Server.Data.Events;

public sealed record BingoNativeContent(IReadOnlyDictionary<byte, byte[]> Boards, IReadOnlyDictionary<byte, byte> Answers)
{
    public const int Width = 9;
    public const int CellCount = Width * Width;
    public const int Center = CellCount / 2;
}

public sealed record BingoNativeProgress(byte BoardKey, byte[] Marks, int Day, int Awarded, int Clears, bool ResetUsed,
    int ClaimedThrough);

public sealed record BingoNativeView(BingoNativeProgress Progress, ushort[] BoxCounts, int Lines, ushort ResetClearRequirement,
    byte AvailableResets);

public enum BingoNativeAction { Open, Quiz, Claim, Reset }
public enum BingoNativeStatus { Ok, Unavailable, NoBox, WrongAnswer, NotEarned, AlreadyDone, ResetUnavailable }
