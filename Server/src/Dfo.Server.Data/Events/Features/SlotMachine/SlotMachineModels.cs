namespace Dfo.Server.Data.Events;

public static class SlotMachineActivity
{
    public const int EventId = 184;
}

public enum SlotMachineAction { Status, Start, Stop, OpenWindow, Execute }

public enum SlotMachineStatus { Open, Closed, UnavailableHere, Ready, NoRounds, NoPendingRound, Settled }

public readonly record struct SlotMachineReels(byte First, byte Second, byte Third)
{
    public bool IsMatch => First == Second && First == Third;
}

public sealed record SlotMachineDay(int Settled, SlotMachineReels? Pending, int RecommendedClears = 0);

public sealed record SlotMachineView(int DailyRounds, int Settled, bool Pending, int RecommendedClears)
{
    public int Remaining => Math.Max(0, DailyRounds - Settled);
}

public sealed record SlotMachinePayout(SlotMachineReels Reels, int ItemId, int Count);

public sealed record SlotMachineResult(SlotMachineStatus Status, SlotMachineView? View = null, SlotMachinePayout? Payout = null);
