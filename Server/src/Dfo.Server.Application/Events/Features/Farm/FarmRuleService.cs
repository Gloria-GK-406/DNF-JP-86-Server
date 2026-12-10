using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class FarmRuleService(IFarmContentSource content, IDungeonDefinitionSource dungeons)
{
    private const int MaxLevel = 4;
    private const int MaxPlots = MaxLevel * 2;
    internal const int MaterialId = 10005976;
    internal static ItemDeliveryGrant ClearReward { get; } = new(MaterialId, 1);
    internal static ItemDeliveryGrant StarterReward { get; } = new(MaterialId, 24);
    internal static ItemDeliveryGrant TimedReward { get; } = new(10006001, 1);

    private const int DailyFeedLimit = 18;
    private const int MaturePlot = 101;
    private static readonly (int Threshold, int Item)[] Rewards =
        [(20, 10006003), (40, 10006003), (60, 10006003), (80, 10006003), (100, 10005980),
            (120, 10005980), (140, 10005980), (160, 10005980), (180, 10005980), (200, 10005982),
            (250, 10005977), (300, 10005983), (350, 10005984), (400, 10005985), (450, 10005996),
            (500, 10005986), (550, 10005985), (600, 10005989), (650, 10005987), (700, 10006019),
            (750, 10005992), (800, 10005987), (850, 10005993), (900, 10005988)];
    private static int ExpansionCost(int level) => level switch
    {
        1 => 20, 2 => 40, 3 => 75, _ => throw new ArgumentOutOfRangeException(nameof(level)),
    };

    internal int? ReadFeedSeconds() => content.FeedSeconds() is > 0 and var seconds ? seconds : null;

    internal static bool IsEligibleClear(DungeonRunState run, SelectedSessionIdentity player) =>
        run is { ClearOpen: true, Layout: { IsPractice: false, Mode.Kind: DungeonRunKind.Ordinary } }
        && run.ClearParticipants.Any(member => member.CharacterId == player.CharacterId && member.AccountId == player.AccountId);

    internal static FarmProgress ReadProgress(FarmProgress? saved, long day)
    {
        if (saved is null) return new(1, 0, 0, new byte[MaxPlots], day, 0);
        return saved.Day == day ? saved : saved with { Day = day, FeedClaims = 0 };
    }

    internal static FarmProgress AdvanceTimer(FarmProgress current, long elapsed, int feedSeconds) =>
        current with { TimerSeconds = (int)Math.Clamp(current.TimerSeconds + Math.Max(0, elapsed), 0, feedSeconds) };

    internal static IEnumerable<(int Threshold, int Item)> ReachedRewards(FarmProgress before, FarmProgress after) =>
        Rewards.Where(reward => before.Score < reward.Threshold && after.Score >= reward.Threshold);

    internal async ValueTask<bool> IsRecommendedAsync(int dungeonId, int level, CancellationToken ct) =>
        await dungeons.GetAsync(dungeonId, ct).ConfigureAwait(false) is { } dungeon
        && DungeonRecommendation.IsRecommended(dungeon, level);

    internal static FarmView View(FarmProgress progress, int feedSeconds) => new(progress.Level, progress.Score,
        Math.Max(0, feedSeconds - progress.TimerSeconds), progress.FeedClaims, DailyFeedLimit, feedSeconds,
        progress.Plots.Take(Capacity(progress.Level)).ToArray());

    internal static (FarmStatus Status, FarmProgress Next, int Cost) Plan(FarmProgress current, FarmMove move, int feedSeconds)
    {
        var (status, next, cost) = PlanAction(current, move, feedSeconds);
        if (cost > 0) next = next with { Score = checked(current.Score + cost) };
        return (status, next, cost);
    }

    private static (FarmStatus Status, FarmProgress Next, int Cost) PlanAction(FarmProgress current, FarmMove move, int feedSeconds)
    {
        switch (move.Action)
        {
            case FarmAction.Show: return (FarmStatus.Open, current, 0);
            case FarmAction.Feed:
                if (current.FeedClaims >= DailyFeedLimit) return (FarmStatus.FeedFull, current, 0);
                if (current.TimerSeconds < feedSeconds) return (FarmStatus.FeedNotReady, current, 0);
                return (FarmStatus.FeedCollected, current with { TimerSeconds = 0, FeedClaims = current.FeedClaims + 1 }, 0);
            case FarmAction.Expand:
                if (current.Level >= MaxLevel) return (FarmStatus.MaxLevel, current, 0);
                if (move.Target != 0 && move.Target != current.Level + 1) return (FarmStatus.NextLevel, current, 0);
                return (FarmStatus.Expanded, current with { Level = current.Level + 1 }, ExpansionCost(current.Level));
        }
        var capacity = Capacity(current.Level);
        var index = move.Plot == 0 && move.Action == FarmAction.Plant ? Array.IndexOf(current.Plots, (byte)0, 0, capacity) : move.Plot - 1;
        if (index < 0 || index >= capacity) return (FarmStatus.PlotOutOfRange, current, 0);
        var plot = current.Plots[index];
        if (move.Action == FarmAction.Plant)
            return plot == 0 ? (FarmStatus.Planted, SetPlot(current, index, 1), 1) : (FarmStatus.Occupied, current, 0);
        if (move.Action != FarmAction.Tend) return (FarmStatus.Help, current, 0);
        if (plot == 0) return (FarmStatus.Empty, current, 0);
        if (plot >= MaturePlot) return (FarmStatus.Mature, current, 0);
        if (move.Target != 0 && move.Target != plot) return (FarmStatus.NextStage, current, 0);
        return (FarmStatus.Tended, SetPlot(current, index, (byte)(plot + 1)), 1);
    }

    private static FarmProgress SetPlot(FarmProgress current, int index, byte value)
    {
        var plots = (byte[])current.Plots.Clone();
        plots[index] = value;
        return current with { Plots = plots };
    }

    private static int Capacity(int level) => level * 2;
}
