using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed record LuckyPickPrize(int ItemId, int Count, int Weight);

internal sealed record LuckyPickRules(int DailyDraws, int GuaranteedDraw, LuckyPickPrize[] Prizes)
{
    internal const int CellCount = 100;

    // Missing in already frozen seasons; those continue to use the original fixed daily allowance.
    public bool EarnedChances { get; init; }

    private static int Multiplier(DateOnly day) => day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? 2 : 1;

    internal bool CanEarnFromClear(DateOnly day, int clears) =>
        clears < LuckyPickActivity.MaximumRecommendedClears / Multiplier(day);

    internal int Remaining(DateOnly day, LuckyPickDay? progress, int usedToday, int revealed) =>
        Math.Min(CellCount - revealed, Math.Max(0, Allowance(day, progress) - usedToday));

    private int Allowance(DateOnly day, LuckyPickDay? progress) => EarnedChances
        ? (progress?.LoggedIn == true ? Multiplier(day) : 0)
            + Math.Min(LuckyPickActivity.DailyDungeonChanceCap,
                (progress?.RecommendedClears ?? 0) / LuckyPickActivity.ClearsPerChance * Multiplier(day))
        : DailyDraws;

    internal static LuckyPickRules Defaults() => new(3, 4,
        [new(3030, 8, 70), new(3032, 4, 20), new(3031, 2, 10)]) { EarnedChances = true };

    internal bool IsValid =>
        DailyDraws is >= 1 and <= 10 && GuaranteedDraw >= 2 && GuaranteedDraw <= DailyDraws * 7
        && Prizes is { Length: >= 2 and <= 10 }
        && Prizes.All(p => p is { ItemId: > 0, Count: >= 1 and <= 100, Weight: >= 1 and <= 100_000 })
        && Prizes.Select(p => p.ItemId).Distinct().Count() == Prizes.Length;

    // The final prize is the guaranteed tier; a natural hit also resets the streak.
    internal (LuckyPickPrize Prize, int MissesAfter) Draw(int misses, ILotteryRandomSource random)
    {
        var guaranteed = Prizes[^1];
        if (misses >= GuaranteedDraw - 1) return (guaranteed, 0);
        var roll = random.NextInt64(Prizes.Sum(p => (long)p.Weight));
        foreach (var prize in Prizes)
        {
            if (roll < prize.Weight) return (prize, prize == guaranteed ? 0 : misses + 1);
            roll -= prize.Weight;
        }
        throw new InvalidOperationException("Lucky pick roll exceeded its prize pool.");
    }
}
