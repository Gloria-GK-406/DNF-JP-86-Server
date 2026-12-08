using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed record YundyRunOptions(bool Enabled, int DailyEntries, int LimitSeconds, int MaxPickups,
    int FinishBonus, bool GrantRewards);

internal sealed record YundyRunEntryPlan(DungeonEntryFacts Facts, DungeonAdmissionOptions Admission,
    DungeonRunMode.YundyRun Mode, int DailyLimit);

internal sealed class YundyRunRuleService(YundyRunOptions options, IEntryPlacementRuleService placement)
{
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
}
