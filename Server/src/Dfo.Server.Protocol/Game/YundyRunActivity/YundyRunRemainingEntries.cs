using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.StateSynchronization;

namespace Dfo.Server.Protocol.Game.YundyRunActivity;

internal sealed class YundyRunClientParticipant(IYundyRunDomainService activity) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(
        ManagedEventClientContext context, CancellationToken ct)
    {
        var anchor = context switch
        {
            ManagedEventClientContext.Entry => ManagedEventClientAnchor.EntryAfterSchedules,
            ManagedEventClientContext.Refresh { Reason: EventRefreshReason.ManagedEventChanged { EventId: YundyRun.ManagedEventId }
                or EventRefreshReason.EventSignal { EventId: YundyRun.ManagedEventId } } => ManagedEventClientAnchor.RefreshTail,
            ManagedEventClientContext.TownReturn { OwnState: true } => ManagedEventClientAnchor.AfterTownReturn,
            ManagedEventClientContext.TownAreaArrival => ManagedEventClientAnchor.AfterTownAreaArrival,
            _ => (ManagedEventClientAnchor?)null,
        };
        if (anchor is null || await activity.ReadRemainingEntriesAsync(context.Session.AccountId, context.At, ct).ConfigureAwait(false) is not { } count)
            return [];
        return [new(anchor.Value, [new AccountDungeonRemainingEntries(YundyRun.DungeonId, count)])];
    }
}
