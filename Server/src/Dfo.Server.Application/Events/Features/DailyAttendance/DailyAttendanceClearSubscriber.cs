using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Events;

/// <summary>
/// Counts a paid ordinary clear the character took part in toward daily attendance. The run is consumed by the
/// record, so a redelivered settlement fact changes nothing.
/// </summary>
internal sealed class DailyAttendanceClearSubscriber(IDailyAttendanceDomainService attendance, IEventService events)
    : IDomainEventSubscriber<DungeonClearSettled>
{
    public async ValueTask HandleAsync(DomainEventEnvelope<DungeonClearSettled> message, CancellationToken ct)
    {
        var clear = message.Payload;
        if (!clear.Awarded || !clear.IsOrdinaryClear || !clear.Participated) return;
        if (await attendance.RecordClearAsync(clear.Account, clear.Character, clear.RunId.Value, clear.DungeonId,
                clear.SettlementLevel, clear.SettledAt, ct).ConfigureAwait(false))
            await events.EnqueueAsync(new ManagedEventProgressChanged(clear.Character,
                DailyAttendanceEvent.Definition.EventId, ManagedEventProgressChanged.DungeonClearKind), ct).ConfigureAwait(false);
    }
}
