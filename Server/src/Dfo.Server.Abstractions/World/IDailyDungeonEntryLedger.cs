using Dfo.Server.Data.Accounts;

namespace Dfo.Server.Abstractions.World;

public interface IDailyDungeonEntryLedger
{
    ValueTask<int> ReadConsumedAsync(int dungeonId, AccountId account, DateOnly day, CancellationToken ct);
    ValueTask<bool> TryConsumeAsync(int dungeonId, AccountId account, DateOnly day, DungeonRunId run, int limit, CancellationToken ct);
}
