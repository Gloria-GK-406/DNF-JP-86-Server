using Dfo.Server.Data.World;

namespace Dfo.Server.Data.Events;

public enum MahjongAction { Start, Draw, Discard }
public enum MahjongStage { Draw, Discard, NextRound, Finished }
public enum MahjongOutcome : byte { Playing, Won, Lost }

public sealed record MahjongRoundRules(int Groups, int Exchanges, int RewardItem, int RewardCount);
public sealed record MahjongDefinition(int MinimumLevel, int MaximumAttempts, int ClearsPerAttempt, MahjongRoundRules[] Rounds)
{
    public const int EventId = 2248;
}
public sealed record MahjongSettings(bool PromptWindow = false, bool AwardTickets = true);

public sealed record MahjongHand(Guid GameId, SelectedSessionIdentity Owner, long TownVisit, int Round, MahjongStage Stage,
    int DrawsLeft, byte[] Tiles, byte[] Deck, int DeckIndex, MahjongOutcome Outcome = MahjongOutcome.Playing);
public sealed record MahjongDay(int Clears = 0, int Spent = 0, MahjongHand? Hand = null);
public sealed record MahjongAvailability(int Attempts, bool PromptWindow);
public sealed record MahjongBoard(int Round, int DrawsLeft, MahjongOutcome Outcome, byte[] Tiles, byte[] Groups);
public sealed record MahjongMove(MahjongBoard? Board = null, int? Attempts = null)
{
    public bool Succeeded => Board is not null;
}
