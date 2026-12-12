using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Events;

/// <summary>A paid ordinary clear the character took part in counts toward daily attendance.</summary>
internal sealed class DailyAttendanceClearSubscriber(IDailyAttendanceDomainService attendance, IEventService events)
    : ManagedEventClearProgressSubscriber<DailyAttendanceEvent>(events)
{
    protected override bool Accepts(DungeonClearSettled clear) => clear is { Awarded: true, IsOrdinaryClear: true, Participated: true };

    protected override ValueTask<bool> RecordAsync(DungeonClearSettled clear, CancellationToken ct) =>
        attendance.RecordClearAsync(clear.Account, clear.Character, clear.RunId.Value, clear.DungeonId, clear.SettlementLevel,
            clear.SettledAt, ct);
}
