using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.Persistence;

public sealed record DailyChallengeSeedGroup(int Index, int ContentId, IReadOnlyList<DailyChallengeSeedEntry> Entries);
public sealed record DailyChallengeSeedEntry(int QuestId, int Target);

public interface IDailyChallengeStore
{
    ValueTask<long?> FindPeriodAsync(CharacterId character, CancellationToken ct);
    ValueTask ReplaceAsync(CharacterId character, long period, IReadOnlyList<DailyChallengeSeedGroup> groups, CancellationToken ct);
    ValueTask<bool> AdvanceAsync(CharacterId character, long period, Guid source, int quest, CancellationToken ct);
    ValueTask<bool> MarkGroupClaimedAsync(CharacterId character, int index, DateTimeOffset at, CancellationToken ct);
    ValueTask<bool> SetRemainingAsync(CharacterId character, long period, int quest, int remaining, CancellationToken ct);
}
