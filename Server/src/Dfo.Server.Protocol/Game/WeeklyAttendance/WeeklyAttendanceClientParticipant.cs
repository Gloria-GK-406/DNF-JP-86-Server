using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.Events;
using Dfo.Server.Protocol.Game.ManagedEvents;

namespace Dfo.Server.Protocol.Game.WeeklyAttendance;

internal sealed class WeeklyAttendanceClientParticipant(IWeeklyAttendanceDomainService attendance) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context,
        CancellationToken cancellationToken)
    {
        if (context is ManagedEventClientContext.Refresh { Reason: EventRefreshReason.EventSignal signal }
            && (signal.EventId != WeeklyAttendanceEvent.Definition.EventId || signal.Kind is not (WeeklyAttendanceEvent.ClaimRefreshKind or ManagedEventProgressChanged.DungeonClearKind)))
            return [];

        var state = await attendance.StateAsync(context.Session.AccountId, context.At, cancellationToken).ConfigureAwait(false);
        var anchor = context.Moment == ManagedEventClientMoment.Entry
            ? ManagedEventClientAnchor.EntryAfterInformation : ManagedEventClientAnchor.RefreshAfterInformation;
        return [new(anchor, [new WeeklyAttendanceStateMessage(state)])];
    }
}
