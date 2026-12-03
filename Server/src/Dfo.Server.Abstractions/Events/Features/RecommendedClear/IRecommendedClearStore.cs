using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.Events;

public interface IRecommendedClearStore
{
    ValueTask<bool> HasProgressAsync(string season, CancellationToken ct);

    /// <summary>Records a new eligible run and returns the resulting count, or null for a duplicate or a capped day.</summary>
    ValueTask<int?> RecordAsync(string season, CharacterId character, DateOnly day, Guid runId, int cap, CancellationToken ct);
}
