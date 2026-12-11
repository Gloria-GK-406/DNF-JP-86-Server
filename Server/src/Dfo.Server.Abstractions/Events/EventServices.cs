using Dfo.Server.Data.Events;
using Dfo.Server.Data.Accounts;
namespace Dfo.Server.Abstractions.Events;

/// <summary>
/// Calendar rows the trunk sends outside any managed event, such as the Anton raid channel marker. Managed events
/// declare their rows instead (Document/ManagedEvents.md).
/// </summary>
public interface ITrunkEventInfoDomainService
{
    ValueTask<EventInfo[]> GetEventInfoEntriesAsync(AccountId account, DateTimeOffset now, CancellationToken ct);
}

public interface IEventManagementDomainService
{
    ValueTask<ManagedEventList> ListAsync(DateTimeOffset now, CancellationToken ct);
    /// <summary>Whether the declared managed event is open now; a declaration type that was never registered throws instead of reading as closed.</summary>
    ValueTask<bool> IsOpenAsync<TDeclaration>(DateTimeOffset now, CancellationToken ct)
        where TDeclaration : class, IManagedEventDeclaration;
    ValueTask<EventInfo[]> GetEventInfoListAsync(AccountId account, DateTimeOffset now, CancellationToken ct);
    ValueTask<ManagedEventList> ChangeAsync(EventChange change, string actor, DateTimeOffset now, CancellationToken ct);
}
public interface IEventPersistence
{
    ValueTask AcquireWriteAsync(CancellationToken ct);
    ValueTask<EventConfiguration?> ConfigurationAsync(int eventId, CancellationToken ct);
    ValueTask<bool> SaveAsync(int eventId, long expectedRevision, EventConfiguration configuration, CancellationToken ct);
    ValueTask<bool> TryRecordConsumedRunAsync(int eventId, string season, AccountId account, Guid run, CancellationToken ct);
}

public interface IEventPlayerProjectionDomainService
{
    ValueTask<EventPlayerSnapshot> ReadAtAsync(AccountId account, DateTimeOffset at, CancellationToken ct);
    ValueTask<(DateTimeOffset At, EventPlayerSnapshot Snapshot)> ReadNowAsync(AccountId account, CancellationToken ct);
}
