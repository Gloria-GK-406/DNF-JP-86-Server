using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Events;

/// <summary>Any paid clear counts toward the account's weekly attendance; the rules decide whether it is recommended.</summary>
internal sealed class WeeklyAttendanceClearSubscriber(IWeeklyAttendanceDomainService attendance, IEventService events)
    : ManagedEventClearProgressSubscriber<WeeklyAttendanceEvent>(events)
{
    protected override bool Accepts(DungeonClearSettled clear) => clear.Awarded;

    protected override ValueTask<bool> RecordAsync(DungeonClearSettled clear, CancellationToken ct) =>
        attendance.RecordClearAsync(clear.Account, clear.RunId.Value, clear.DungeonId, clear.SettlementLevel, clear.SettledAt, ct);
}
