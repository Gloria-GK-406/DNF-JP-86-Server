namespace Dfo.Server.Data.Events;

public sealed record GuessNumberState(byte[] Digits, long Day, int Answer, int High, int Low,
    int RoundAttempts, int DailyWins, int TotalWins, int TotalAttempts, bool DailyClaimed, byte Milestones)
{
    public static GuessNumberState Empty(long day) => new(new byte[10], day, 0, 100, -1, 0, 0, 0, 0, false, 0);
}

public sealed record GuessNumberResult(int Result, GuessNumberState? State)
{
    public static GuessNumberResult Refused { get; } = new(0, null);
}
