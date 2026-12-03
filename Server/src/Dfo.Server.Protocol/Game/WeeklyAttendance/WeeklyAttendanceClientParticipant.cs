using Dfo.Server.Abstractions.Events;
using Dfo.Server.Protocol.Game.ManagedEvents;

namespace Dfo.Server.Protocol.Game.WeeklyAttendance;

internal sealed class WeeklyAttendanceClientParticipant(IWeeklyAttendanceDomainService attendance) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context,
        CancellationToken cancellationToken)
    {
        var state = await attendance.StateAsync(context.Session.AccountId, context.At, cancellationToken).ConfigureAwait(false);
        var anchor = context.Moment == ManagedEventClientMoment.Entry
            ? ManagedEventClientAnchor.EntryAfterInformation : ManagedEventClientAnchor.RefreshAfterInformation;
        return [new(anchor, [new WeeklyAttendanceStateMessage(state)])];
    }
}
