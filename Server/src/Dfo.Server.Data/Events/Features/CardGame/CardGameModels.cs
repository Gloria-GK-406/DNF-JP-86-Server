namespace Dfo.Server.Data.Events;

public sealed record EventPlayingCard(int ItemId, int Grade, int Type, int Power);
public enum CardGameRewardKind { Compound, DailyWin, Attendance, DifficultyWin, Special }
public sealed record CardGameReward(CardGameRewardKind Kind, int Difficulty, int Target, int ItemId, int Count);

public sealed record CardGameDefinition(IReadOnlyDictionary<int, EventPlayingCard> Cards,
    int[][] OpponentGrades, int[] UpgradeWeights, CardGameReward[] Rewards);

public sealed record CardGameMatch(string Connection, long Generation, long Visit, long EventRevision, DateTimeOffset StartedAt, int Difficulty,
    int[] Player, int[] Opponent, int UsedCards = 0, int Rounds = 0, int Wins = 0);

public sealed record CardGameProgress(DateOnly Day, int[] Attempts, int[] WinsByDifficulty,
    int DailyWins = 0, int SpecialWins = 0, int Compounds = 0, int CompletedGames = 0, int Claimed = 0,
    CardGameMatch? Match = null)
{
    public static CardGameProgress Empty(DateOnly day) => new(day, new int[5], new int[5]);
}

public enum CardGameAction { Start = 1, Play = 2, Exit = 3, Claim = 4 }
public sealed record CardGameMove(CardGameAction Action, int Difficulty, int[] Cards, int Card, int Reward);
public sealed record CardGameTurn(CardGameAction Action, int[] Player, int[] Opponent,
    int RoundResult = 0, int MatchResult = 0, int PlayerIndex = -1, int EnemyCard = -1, int EnemyIndex = -1);
public sealed record CardGameStatus(CardGameProgress Progress, byte[] RewardFlags);
public sealed record CardGameTurnReceipt(CardGameTurn Turn, CardGameStatus Status);
public sealed record CardGameEntrance(byte Town, byte Area, int X, int Y)
{
    public const int NativeNpcId = 20137;
}
