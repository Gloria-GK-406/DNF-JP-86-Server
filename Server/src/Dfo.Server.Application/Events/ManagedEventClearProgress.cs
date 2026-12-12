using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.DomainEvents;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

/// <summary>
/// The one shape an activity takes to count a settled clear: it says which clears it accepts and records one in its
/// own reliable transaction; when the record asks for it, the clearing character is refreshed with the activity's own
/// <c>dungeon-clear</c> signal. Records are keyed by the run, so a redelivered fact changes nothing.
/// </summary>
internal abstract class ManagedEventClearProgressSubscriber<TEvent>(IEventService events) : IDomainEventSubscriber<DungeonClearSettled>
    where TEvent : IManagedEventDeclaration
{
    public async ValueTask HandleAsync(DomainEventEnvelope<DungeonClearSettled> message, CancellationToken ct)
    {
        var clear = message.Payload;
        if (!Accepts(clear) || !await RecordAsync(clear, ct).ConfigureAwait(false)) return;
        await events.EnqueueAsync(new ManagedEventProgressChanged(clear.Character, TEvent.Definition.EventId,
            ManagedEventProgressChanged.DungeonClearKind), ct).ConfigureAwait(false);
    }

    /// <summary>Whether this clear counts for the activity at all, before its own rules are asked.</summary>
    protected abstract bool Accepts(DungeonClearSettled clear);

    /// <summary>
    /// Records the clear and reports whether the clearing character's client must be refreshed now. An activity whose
    /// state reaches the client at its own moment, such as the town return that ends the run, records and answers false.
    /// </summary>
    protected abstract ValueTask<bool> RecordAsync(DungeonClearSettled clear, CancellationToken ct);
}

internal static class ManagedEventClearProgressRegistration
{
    internal static IServiceCollection AddManagedEventClearProgress<TEvent, TSubscriber>(this IServiceCollection services)
        where TEvent : IManagedEventDeclaration
        where TSubscriber : ManagedEventClearProgressSubscriber<TEvent> =>
        services.AddDomainSubscriber<DungeonClearSettled, TSubscriber>($"{TEvent.Definition.TypeKey}.dungeon-clear",
            DomainEventDeliveryPolicy.Reliable);
}
