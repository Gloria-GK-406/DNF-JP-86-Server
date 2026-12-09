using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed record SlotMachineSymbol(int ItemId, int Count, int Weight);

internal sealed record SlotMachineRules(int WeekdayRounds, int WeekendRounds, int FallbackItemId,
    int FallbackCount, SlotMachineSymbol[] Reels, int DailyCap = 12, int MissWeight = 1500)
{
    internal const int SymbolCount = 6;
    private const int RecommendedClearLimit = 24;

    // Symbol order follows [image index] in event/slotmachineevent.evt.
    internal static SlotMachineRules Defaults() => new(3, 5, 0, 0,
        [new(490002896, 1, 500), new(490002891, 1, 2000), new(490002893, 1, 1500),
         new(490002894, 1, 1000), new(490002892, 1, 1000), new(490002895, 1, 2500)]);

    internal bool IsValid => WeekdayRounds is >= 1 and <= 20 && WeekendRounds is >= 1 and <= 20
        && DailyCap is >= 1 and <= 20 && MissWeight is >= 0 and <= 100_000
        && ((FallbackItemId == 0 && FallbackCount == 0) || (FallbackItemId > 0 && FallbackCount is >= 1 and <= 100))
        && Reels is { Length: SymbolCount }
        && Reels.All(row => row is { ItemId: > 0, Count: >= 1 and <= 100, Weight: >= 1 and <= 100_000 });

    internal bool CanCountClear(int recommendedClears) => recommendedClears < RecommendedClearLimit;

    internal int RoundsOn(DateOnly day, int recommendedClears)
    {
        var loginRounds = day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? WeekendRounds : WeekdayRounds;
        return Math.Min(Math.Max(DailyCap, loginRounds), loginRounds + recommendedClears / 2);
    }

    internal SlotMachineReels Spin(ILotteryRandomSource random)
    {
        var total = Reels.Sum(row => (long)row.Weight);
        var roll = random.NextInt64(total + MissWeight);
        if (roll < total)
        {
            var symbol = Draw(roll);
            return new(symbol, symbol, symbol);
        }

        var first = (byte)random.NextInt64(SymbolCount);
        var second = (byte)random.NextInt64(SymbolCount);
        var offset = random.NextInt64(SymbolCount - 1) + 1;
        return new(first, second, (byte)((first + offset) % SymbolCount));
    }

    internal SlotMachinePayout Payout(SlotMachineReels reels) => reels.IsMatch
        ? new(reels, Reels[reels.First].ItemId, Reels[reels.First].Count)
        : new(reels, FallbackItemId, FallbackCount);

    private byte Draw(long roll)
    {
        for (byte index = 0; index < Reels.Length; index++)
        {
            roll -= Reels[index].Weight;
            if (roll < 0) return index;
        }
        throw new InvalidOperationException("Slot machine draw exceeded its configured weights.");
    }
}
