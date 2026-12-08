using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed record YundyRunOptions(bool Enabled, int DailyEntries, int LimitSeconds, int MaxPickups,
    int FinishBonus, bool GrantRewards);

internal sealed record YundyRunEntryPlan(DungeonEntryFacts Facts, DungeonAdmissionOptions Admission,
    DungeonRunMode.YundyRun Mode, int DailyLimit);

internal sealed record YundyRunReward(int ItemId, int Count, DateTimeOffset MailExpiresAt);

internal abstract record YundyRunReportDecision
{
    internal sealed record Progress(int ReportedPickups) : YundyRunReportDecision;
    internal sealed record Settlement(YundyRunReward? Reward) : YundyRunReportDecision;
}

internal sealed record YundyRunExchangeOffer(int ItemId, int ShopId, int NpcId);

internal sealed class YundyRunRuleService(YundyRunOptions options, IEntryPlacementRuleService placement)
{
    private const uint FinishMarker = 50;
    private const uint MaxProgressBatch = 40;
    // The client's finish animation and network delivery follow the gameplay timer.
    private static readonly TimeSpan ReportGrace = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan MinimumFinishTime = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan RewardMailLifetime = TimeSpan.FromDays(15);
    private static readonly DungeonAdmissionOptions Admission = new() { RequireMinimumLevel = true, ConsumesFatigue = false };
    private readonly int dailyLimit = Math.Clamp(options.DailyEntries, 1, 20);
    private readonly DungeonRunMode.YundyRun mode = new(new(Math.Clamp(options.LimitSeconds, 10, 300),
        Math.Clamp(options.MaxPickups, 1, 999), Math.Clamp(options.FinishBonus, 0, 200), options.GrantRewards));

    public bool Enabled => options.Enabled;

    public byte RemainingEntries(int consumed) => (byte)Math.Max(0, dailyLimit - consumed);

    public async ValueTask<YundyRunEntryPlan?> PlanEntryAsync(DungeonEntryContext context, CancellationToken ct)
    {
        if (context.DungeonId != YundyRun.DungeonId || context.Participants.Count != 1
            || context.RequestMode != 0 || context.PracticeMode != 0 || context.MirrorQuestId is not null
            || context.Facts.Difficulty is not (DungeonDifficulty.Normal or YundyRun.Difficulty)
            || context.Facts.Intent.Kind is not DungeonEntryIntentKind.Directed
            || context.Facts.Intent.SelectionOrigin is not { } origin
            || !await placement.IsSeriaRoomAsync(origin.TownId, origin.AreaId, ct).ConfigureAwait(false))
            return null;

        // The NPC requests wire difficulty 0; the PVF assigns difficulty 1 to the track pool.
        var facts = context.Facts with { Difficulty = YundyRun.Difficulty };
        return new(facts, Admission, mode, dailyLimit);
    }

    public YundyRunReportDecision? EvaluateReport(YundyRunRules rules, YundyRunReport report, int reportedPickups,
        DateTimeOffset startedAt, DateTimeOffset now)
    {
        var elapsed = now - startedAt;
        var withinWindow = elapsed <= TimeSpan.FromSeconds(rules.LimitSeconds) + ReportGrace;
        if (report.Kind == YundyRunReportKind.Progress)
        {
            if (!withinWindow || report.Pending is 0 or > MaxProgressBatch || report.Total != 0 || report.Bonus != 0)
                return null;
            return new YundyRunReportDecision.Progress(Math.Min(rules.MaxPickups, reportedPickups + (int)report.Pending));
        }

        if (report.Kind != YundyRunReportKind.Result || report.Bonus is not (0 or FinishMarker)
            || report.Total < report.Bonus || report.Pending > rules.MaxPickups
            || report.Bonus != 0 && elapsed < MinimumFinishTime)
            return null;

        if (!withinWindow || !rules.GrantRewards)
            return new YundyRunReportDecision.Settlement(null);

        var corroborated = reportedPickups + (int)report.Pending;
        var collected = (int)Math.Min(report.Total - report.Bonus, Math.Min(rules.MaxPickups, corroborated));
        var awarded = collected + (report.Bonus == FinishMarker ? rules.FinishBonus : 0);
        return new YundyRunReportDecision.Settlement(awarded > 0
            ? new(YundyRun.RewardItemId, awarded, now + RewardMailLifetime)
            : null);
    }

    public YundyRunExchangeOffer? ExchangeOffer(int offer) =>
        offer is >= 1 and <= 5 ? new(490003400 + offer, YundyRun.ShopId, YundyRun.ShopNpcId) : null;
}
