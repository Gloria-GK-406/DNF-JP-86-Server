using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Transactions;

namespace Dfo.Server.Application.Events;

internal sealed class ManagedEventLifecycleDomainService(ManagedEventConfigurationDomainService configurations,
    IManagedEventActivationPersistence store, IEventService facts, IDomainTransactionAccessor transactions)
    : IManagedEventLifecycleDomainService
{
    public IReadOnlyList<int> EventIds => configurations.All.Select(e => e.Definition.EventId).Order().ToArray();
    public ValueTask<ManagedEventActivationState?> AppliedAsync(int eventId, CancellationToken ct) => store.ReadAsync(eventId, ct);

    public async ValueTask<bool> ReconcileAsync(int eventId, DateTimeOffset now, CancellationToken ct, bool notifyClients = true)
    {
        if (transactions.Current is null || transactions.Current.IsReadOnly)
            throw new InvalidOperationException("Managed event reconciliation requires a writable command transaction.");
        var managedEvent = configurations.Find(eventId) ?? throw new KeyNotFoundException($"Managed event {eventId} is not registered.");
        var configuration = await configurations.ReadAsync(managedEvent.Definition, ct).ConfigureAwait(false);
        var active = await configurations.IsOpenAsync(managedEvent, configuration, now, ct).ConfigureAwait(false);
        var previous = await store.ReadAsync(eventId, ct).ConfigureAwait(false);
        if (previous is not null && previous.Active == active && previous.ConfigurationRevision == configuration.Revision)
            return false;
        var change = new ManagedEventActivationChanged(eventId, active, configuration.Revision, now);
        await store.SaveAsync(eventId, new(active, configuration.Revision, now), ct).ConfigureAwait(false);
        // Configuration edits already enqueue their own refresh; clock transitions need this one.
        if (notifyClients && previous?.Active != active && (previous is not null || active))
            await facts.EnqueueAsync(change, ct).ConfigureAwait(false);
        return true;
    }
}
