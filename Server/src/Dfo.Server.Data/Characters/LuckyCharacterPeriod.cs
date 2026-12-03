using System.Collections.Immutable;

namespace Dfo.Server.Data.Characters;

public sealed record LuckyCharacterPeriod(long Revision, ImmutableArray<int> Jobs)
{
    public static LuckyCharacterPeriod Closed { get; } = new(0, []);
    public bool Includes(int job) => Jobs.Contains(job);
}
