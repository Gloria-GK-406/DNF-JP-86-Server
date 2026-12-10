using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Events;

/// <summary>
/// Counts a paid clear toward the account's weekly attendance. The record is keyed by the run, so a redelivered
/// settlement fact finds the run already consumed and changes nothing.
/// </summary>
internal sealed class WeeklyAttendanceClearSubscriber(IWeeklyAttendanceDomainService attendance, IEventService events)
    : IDomainEventSubscriber<DungeonClearSettled>
{
    public async ValueTask HandleAsync(DomainEventEnvelope<DungeonClearSettled> message, CancellationToken ct)
    {
        var clear = message.Payload;
        if (!clear.Awarded) return;
        if (await attendance.RecordClearAsync(clear.Account, clear.RunId.Value, clear.DungeonId, clear.SettlementLevel,
                clear.SettledAt, ct).ConfigureAwait(false))
            await events.EnqueueAsync(new ManagedEventProgressChanged(clear.Character,
                WeeklyAttendanceEvent.Definition.EventId, ManagedEventProgressChanged.DungeonClearKind), ct).ConfigureAwait(false);
    }
}
