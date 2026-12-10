using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.Events;

public sealed record SeriaCommissionEntry(uint RemainingSeconds, byte Clears, bool Welcome);

public interface ISeriaCommissionDomainService
{
    ValueTask<bool> NeedsEntryAsync(AccountId account, CharacterId character, int level, DateTimeOffset now, CancellationToken ct);

    ValueTask<SeriaCommissionEntry?> EnterAsync(AccountId account, CharacterId character, int level,
        DateTimeOffset now, CancellationToken ct);

    ValueTask RecordClearAsync(AccountId account, CharacterId character, DungeonRunState run,
        DateTimeOffset now, CancellationToken ct);

    ValueTask<bool> CheckAsync(AccountId account, CharacterId character, bool completed,
        DateTimeOffset now, CancellationToken ct);
}

public sealed record SeriaCommissionProgress(CharacterId Character, DateTimeOffset Deadline,
    int CompletionItemId, byte Clears, bool ExpiryAcknowledged);

public interface ISeriaCommissionPersistence
{
    ValueTask<SeriaCommissionProgress?> FindAsync(string season, AccountId account, CancellationToken ct);
    ValueTask<bool> HasDrawnAsync(string season, AccountId account, DateOnly day, CancellationToken ct);
    ValueTask<bool> TryRecordDrawAsync(string season, AccountId account, DateOnly day, CancellationToken ct);
    ValueTask<bool> TryStartAsync(string season, AccountId account, SeriaCommissionProgress progress, CancellationToken ct);
    ValueTask<bool> CountClearAsync(string season, AccountId account, Guid run, int maximum, CancellationToken ct);
    ValueTask AcknowledgeExpiryAsync(string season, AccountId account, CancellationToken ct);
}
