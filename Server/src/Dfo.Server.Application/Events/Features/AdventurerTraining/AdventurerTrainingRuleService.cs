using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;
using Microsoft.Extensions.Configuration;

namespace Dfo.Server.Application.Events;

internal sealed class AdventurerTrainingRuleService(IConfigurationSection configuration, IDungeonDefinitionSource dungeons,
    IItemPlacementRuleService items)
{
    private const int AdultAge = 20, MaximumCompletions = 5, VisitInterval = 600, MaximumVacationScore = 1083;
    internal const int VacationPointCost = 5, VacationCoinCost = 2;
    private static readonly int[] AgeThresholds =
        [0, 15, 30, 60, 90, 150, 210, 270, 330, 483, 637, 790, 943, 1097, 1250, 1469, 1688, 1907, 2127, 2412];
    private static readonly (int Through, int Experience, int Mood, int Coins)[] VacationTiers =
        [(50, 1, 0, 0), (150, 5, 1, 1), (300, 10, 2, 1), (450, 15, 3, 1),
         (600, 20, 4, 2), (750, 25, 5, 2), (MaximumVacationScore, 30, 6, 2)];

    private readonly int town = configuration.GetValue("TownId", 0);
    private readonly int minimumLevel = configuration.GetValue("MinimumLevel", 17);
    private readonly int completionGold = configuration.GetValue("CompletionGold", 0);
    private readonly int completionItem = configuration.GetValue("CompletionItemId", 0);
    private readonly int completionCount = configuration.GetValue("CompletionItemCount", 1);
    private readonly int coinDropPercent = configuration.GetValue("CoinDropPercent", 15);
    private readonly int maximumPoints = configuration.GetValue("MaximumPoints", 200);

    internal async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(CancellationToken ct)
    {
        foreach (var itemId in AdventurerTrainingRewards.RequiredItems)
            if (await items.PlacementForAsync(itemId, ct).ConfigureAwait(false)
                is not { WorldClass: ItemWorldClass.Interchangeable })
                return new($"冒险家养成道具 {itemId} 缺少堆叠物品定义。");
        if (town is < 0 or >= 255 || minimumLevel is < 1 or > 86 || completionGold is < 0 or > 100_000
            || coinDropPercent is < 0 or > 100 || maximumPoints is < 5 or > 9_999 || completionItem < 0
            || completionCount is < 1 or > 99)
            return new("冒险家养成参数超出允许范围。");
        if (completionItem != 0 && await items.PlacementForAsync(completionItem, ct).ConfigureAwait(false)
            is not { WorldClass: ItemWorldClass.Interchangeable })
            return new("冒险家养成奖励需要可堆叠的道具模板。");
        return new(null);
    }

    internal bool IsEntrySourceTown(byte townId) => town == 0 || townId == town;
    internal bool MeetsMinimumLevel(int level) => level >= minimumLevel;
    internal bool CanConsiderCoinDrop(int dropCount, int rank) => coinDropPercent != 0 && dropCount != 0 && rank is >= 0 and <= 3;
    internal bool EarnsCoin(int roll) => roll <= coinDropPercent;
    internal async ValueTask<bool> IsRecommendedAsync(int dungeonId, int level, CancellationToken ct) =>
        await dungeons.GetAsync(dungeonId, ct).ConfigureAwait(false) is { } dungeon
        && DungeonRecommendation.IsRecommended(dungeon, level);

    internal int AddPoints(int points, int earned) => Math.Min(maximumPoints, points + earned);
    internal bool HasPointRoom(AdventurerTrainingProgress state) => state.Points < maximumPoints;
    internal static byte Age(AdventurerTrainingProgress state) =>
        state.Name is null ? (byte)0 : (byte)AgeThresholds.Count(threshold => state.Experience >= threshold);

    internal static AdventurerTrainingProgress Normalize(AdventurerTrainingProgress? state) => state switch
    {
        null => new() { NativeRules = true },
        { NativeRules: true } => state,
        _ => state with { NativeRules = true, Experience = AgeThresholds[Math.Clamp(state.Experience / 4, 0, 19)], Points = 0 },
    };

    internal AdventurerTrainingProgress RecordDailyPoints(AdventurerTrainingProgress state, int day) => state with
    {
        DailyRewardDay = day,
        DailyPointsPending = state.Name is null,
        Points = state.Name is null ? state.Points : AddPoints(state.Points, 3),
    };

    internal AdventurerTrainingProgress SampleOnline(AdventurerTrainingProgress state, string session, long seconds)
    {
        if (seconds <= state.OnlineSampleAt) return state;
        var delta = seconds - state.OnlineSampleAt;
        var creditedSeconds = state.OnlineSession == session && delta <= 45 ? (int)delta : 0;
        var elapsed = state.OnlineSeconds + creditedSeconds;
        return state with
        {
            OnlineSession = session,
            OnlineSampleAt = seconds,
            OnlineSeconds = elapsed % 1200,
            Points = state.Points + (elapsed >= 1200 && HasPointRoom(state) ? 1 : 0),
            VisitOnlineSeconds = state.Name is not null && state.Experience < AgeThresholds[^1]
                ? Math.Min(VisitInterval, state.VisitOnlineSeconds + creditedSeconds) : 0,
        };
    }

    internal (AdventurerTrainingProgress Next, int CoinCost, int CoinReward)? PlanAction(
        AdventurerTrainingProgress state, AdventurerTrainingInput input, int carriedCoins)
    {
        var age = Age(state);
        if (input.Action == AdventurerTrainingAction.Name && state.Name is null && state.Completions < MaximumCompletions
            && input.Name is { Length: >= 1 and <= 8 } name && name.All(char.IsLetterOrDigit))
            return (state with { Name = name, VisitOnlineSeconds = 0, DailyPointsPending = false,
                Points = state.DailyPointsPending ? AddPoints(state.Points, 3) : state.Points }, 0, 0);
        if (input.Action == AdventurerTrainingAction.Restart && age == AdultAge && state.Completions < MaximumCompletions)
            return (state with { Name = null, Experience = 0, Mood = 10, Work = 0, Hobbies = 0, Vacations = 0,
                VisitOnlineSeconds = 0, Vacation = null, Affinity = new ushort[11] }, 0, 0);
        if (age is not (> 0 and < AdultAge)) return null;
        return input.Action switch
        {
            AdventurerTrainingAction.Work when age >= 5 && state.Points >= 3 && state.Mood >= 1 && input.Lane is >= 1 and <= 10
                => (AddExperience(state with { Work = state.Work + 1, Points = state.Points - 3,
                    Mood = Math.Max(0, state.Mood - 2), Affinity = IncreasedAffinity(state, input.Lane) }, 10), 0, 1),
            AdventurerTrainingAction.Hobby when state.Points >= 1 && carriedCoins >= 1
                => (AddExperience(state with { Hobbies = state.Hobbies + 1, Points = state.Points - 1,
                    Mood = Math.Min(10, state.Mood + 3), Affinity = IncreasedAffinity(state, 0) }, 3), 1, 0),
            AdventurerTrainingAction.Visit when state.VisitOnlineSeconds >= VisitInterval
                => (AddExperience(state with { VisitOnlineSeconds = 0 }, 1), 0, 0),
            _ => null,
        };
    }

    internal static (AdventurerTrainingProgress Next, byte Ending)? FinishRound(byte oldAge, AdventurerTrainingProgress state)
    {
        if (oldAge >= AdultAge || Age(state) != AdultAge) return null;
        var highest = Enumerable.Range(0, state.Affinity.Length).MaxBy(i => state.Affinity[i]);
        var ending = (byte)(highest == 0 ? 0 : (highest - 1) * 2 + (state.Mood >= 7 ? 1 : 2));
        var endings = new Dictionary<byte, string>(state.Endings);
        endings.TryAdd(ending, state.Name!);
        return (state with { Completions = state.Completions + 1, Endings = endings }, ending);
    }

    internal static (int LastMilestone, int Boxes)? GrowthReward(byte oldAge, byte newAge)
    {
        var last = Math.Min((int)newAge, AdultAge - 1);
        return oldAge > 0 && last > oldAge
            ? (last, Enumerable.Range(oldAge + 1, last - oldAge).Sum(AdventurerTrainingRewards.GrowthAmount))
            : null;
    }

    internal (IReadOnlyList<ItemDeliveryGrant> Items, int Gold) CompletionReward(byte ending)
    {
        List<ItemDeliveryGrant> grants = [new(AdventurerTrainingRewards.EndingBox(ending), 1)];
        if (completionItem != 0) grants.Add(new(completionItem, completionCount));
        return (grants, completionGold);
    }

    internal static DungeonEntryIntent? AuthorizeVacationSelection(DungeonEntryIntent? selection, TownAreaKey? standing) =>
        (standing ?? selection?.SelectionOrigin) is { TownId: IAdventurerTrainingDomainService.ActivityTown } origin
            ? DungeonEntryIntent.Directed(IAdventurerTrainingDomainService.VacationDungeon) with { SelectionOrigin = origin }
            : selection;

    internal static bool AllowsVacationEntry(DungeonEntryContext entry) =>
        !entry.IsRaidChannel && entry.Participants.Count == 1 && entry.RequestMode == 0 && entry.PracticeMode == 0
        && entry.MirrorQuestId is null && entry.Facts.Intent.Kind == DungeonEntryIntentKind.Directed
        && entry.Facts.Intent.SelectionOrigin is { TownId: IAdventurerTrainingDomainService.ActivityTown }
        && entry.Facts.Difficulty is DungeonDifficulty.Normal or DungeonDifficulty.Adventure;

    internal static bool CanStartVacation(AdventurerTrainingProgress state) =>
        Age(state) is > 0 and < AdultAge && state.Points >= VacationPointCost;

    internal static AdventurerTrainingProgress StartVacation(AdventurerTrainingProgress state, Guid run) =>
        state with { Points = state.Points - VacationPointCost, Vacation = new(run, 0, 0) };

    internal static bool IsValidVacationReport(AdventurerVacationReport report) =>
        report.Phase is 1 or 2 && report.Delta is >= -MaximumVacationScore and <= MaximumVacationScore
        && report.ReportedTotal is >= 0 and <= MaximumVacationScore && (report.Phase != 1 || report.ReportedTotal == 0);

    internal static (AdventurerTrainingProgress Next, int Coins, bool Settled)? PlanVacationReport(
        AdventurerTrainingProgress state, AdventurerVacationReport report, Guid run, DateTimeOffset startedAt, DateTimeOffset now)
    {
        var elapsed = now - startedAt;
        var stamp = now.ToUnixTimeMilliseconds();
        if (state.Vacation is not { Settled: false } vacation || vacation.Run != run || Age(state) is not (> 0 and < AdultAge)
            || elapsed > TimeSpan.FromMinutes(10) || vacation.Score + report.Delta > MaximumVacationScore
            || report.Phase == 1 && stamp - vacation.LastReportAt < 2500 || report.Phase == 2 && elapsed < TimeSpan.FromSeconds(11))
            return null;
        // Only accepted deltas count; the terminal HUD total is informational.
        var score = Math.Max(0, vacation.Score + report.Delta);
        var round = vacation with { Score = score, LastReportAt = stamp, Settled = report.Phase == 2 };
        if (!round.Settled) return (state with { Vacation = round }, 0, false);
        var tier = VacationTiers.First(value => score <= value.Through);
        return (AddExperience(state with { Vacation = round, Vacations = state.Vacations + 1,
            Mood = Math.Min(10, state.Mood + 5 + tier.Mood), Affinity = IncreasedAffinity(state, 0) },
            30 + tier.Experience), tier.Coins, true);
    }

    private static AdventurerTrainingProgress AddExperience(AdventurerTrainingProgress state, int amount) =>
        state with { Experience = Math.Min(AgeThresholds[^1], state.Experience + amount) };

    private static ushort[] IncreasedAffinity(AdventurerTrainingProgress state, int index)
    {
        var affinity = (ushort[])state.Affinity.Clone();
        if (affinity[index] < ushort.MaxValue) affinity[index]++;
        return affinity;
    }
}
