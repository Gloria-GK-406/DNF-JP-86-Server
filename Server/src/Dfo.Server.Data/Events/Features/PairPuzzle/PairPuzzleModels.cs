namespace Dfo.Server.Data.Events;

public sealed record PairPuzzleBoard(byte Id, byte[] Cards);

public sealed record PairPuzzleReward(ushort Points, int ItemId);

public sealed record PairPuzzleDefinition(int MinimumLevel, int MaximumLevel, int DailyFreeChances,
    PairPuzzleBoard[] Boards, PairPuzzleReward[] Rewards);

public sealed record PairPuzzleProgress(long Day, long Granted, long Used, ushort Points, ushort Matched, bool LoginClaimed = false);

public sealed record PairPuzzleState(byte Board, byte[] MatchedCards, ushort Chances, ushort Points);

public sealed record PairPuzzleResult(PairPuzzleState? State, bool Accepted = false, bool Matched = false);

public readonly record struct PairPuzzleSelection(byte FirstRow, byte FirstColumn, byte SecondRow, byte SecondColumn);
