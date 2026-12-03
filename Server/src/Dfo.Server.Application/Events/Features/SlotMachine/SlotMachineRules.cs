using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed record SlotMachineSymbol(int ItemId, int Count, int Weight);

internal sealed record SlotMachineRules(int WeekdayRounds, int WeekendRounds, int FallbackItemId,
    int FallbackCount, SlotMachineSymbol[] Reels)
{
    internal const int SymbolCount = 6;

    // Symbol order follows [image index] in event/slotmachineevent.evt.
    internal static SlotMachineRules Defaults() => new(3, 5, 1000, 1,
        [new(490002896, 1, 500), new(490002891, 1, 2000), new(490002893, 1, 1500),
         new(490002894, 1, 1000), new(490002892, 1, 1000), new(490002895, 1, 2500)]);

    internal bool IsValid => WeekdayRounds is >= 1 and <= 20 && WeekendRounds is >= 1 and <= 20
        && FallbackItemId > 0 && FallbackCount is >= 1 and <= 100
        && Reels is { Length: SymbolCount }
        && Reels.All(row => row is { ItemId: > 0, Count: >= 1 and <= 100, Weight: >= 1 and <= 100_000 });

    internal int RoundsOn(DateOnly day) => day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday
        ? WeekendRounds : WeekdayRounds;

    internal SlotMachineReels Spin(ILotteryRandomSource random)
    {
        var total = Reels.Sum(row => (long)row.Weight);
        return new(Draw(random.NextInt64(total)), Draw(random.NextInt64(total)), Draw(random.NextInt64(total)));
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
