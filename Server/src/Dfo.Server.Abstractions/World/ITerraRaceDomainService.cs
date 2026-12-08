using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.World;

public sealed record TerraRacePlan(string Season, TimeSpan Limit, int RewardItem, int RewardCount);

public sealed record TerraRaceStanding(int Rank, CharacterId Character, string Name, int Milliseconds);

public sealed record TerraRaceBoard(IReadOnlyList<TerraRaceStanding> Leaders, TerraRaceStanding? Personal);

public sealed record TerraRaceResult(int Milliseconds, TerraRaceBoard? Board, bool RewardMailed);

public interface ITerraRaceDomainService
{
    const int EventId = 0x8B;
    const int DungeonId = 3524;
    ValueTask<byte> ReadRemainingEntriesAsync(AccountId account, DateTimeOffset at, CancellationToken ct);
    ValueTask<bool> IsOpenAsync(DateTimeOffset at, CancellationToken ct);
    ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct);
    ValueTask<TerraRaceBoard?> QueryAsync(CharacterId character, CancellationToken ct);
    ValueTask<TerraRaceResult?> SettleAsync(CharacterId character, DungeonRunState run, CancellationToken ct);
}

public interface ITerraRaceDomainStore
{
    ValueTask<bool> RecordAsync(string season, CharacterId character, int milliseconds, DateTimeOffset clearedAt,
        CancellationToken ct);
    ValueTask<TerraRaceBoard> ReadAsync(string season, CharacterId character, CancellationToken ct);
}
