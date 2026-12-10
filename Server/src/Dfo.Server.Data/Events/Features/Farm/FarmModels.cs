using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Data.Events;

public enum FarmAction { Show, Help, Plant, Tend, Expand, Feed }
public readonly record struct FarmMove(FarmAction Action, int Plot = 0, int Target = 0, BusinessSlot? MaterialSlot = null);
public enum FarmStatus
{
    Open, Help, Closed, OutsideTown, StartRequired, Planted, Tended, Expanded, FeedCollected,
    PlotOutOfRange, Occupied, Empty, NextStage, NextLevel, Mature, MaxLevel, InsufficientFeed, FeedNotReady, FeedFull,
}
// A zero plot is vacant; 1..101 represents a sheep from level 1 through level 11 (ten points per level).
public sealed record FarmProgress(int Level, int Score, int TimerSeconds, byte[] Plots, long Day, int FeedClaims);
public sealed record FarmView(int Level, int Score, long SecondsToFeed, int FeedClaims, int FeedClaimLimit, int FeedSeconds,
    IReadOnlyList<byte> Plots);
public sealed record FarmResult(FarmStatus Status, FarmView? View = null, BusinessSlot? DebitSlot = null,
    InventoryItemCoreState? Remaining = null);
