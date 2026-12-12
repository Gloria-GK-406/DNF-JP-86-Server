using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Scheduling;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Scheduling;

namespace Dfo.Server.Application.World;

internal sealed class DailyDungeonEntryRefresh<TEvent>(ISelectedSessionSnapshotQuery sessions, IEventManagementDomainService events,
    ICommandProjections projections, TimeProvider clock) : IScheduledGameplayTask
    where TEvent : class, IManagedEventDeclaration
{
    public async ValueTask<ScheduledTaskBusinessResult> RunAsync(CommandExecutionContext context,
        ScheduledTaskContext scheduled, CancellationToken ct)
    {
        var online = sessions.Snapshot();
        if (online.Count > 0 && await events.IsOpenAsync<TEvent>(clock.GetUtcNow(), ct).ConfigureAwait(false))
            await projections.ProjectAsync(new NotificationAudience.TheseSessions(online),
                new EventsChanged(new EventRefreshReason.EventSignal(TEvent.Definition.EventId, EventRefreshReason.EventSignal.DayResetKind)), ct)
                .ConfigureAwait(false);
        return ScheduledTaskBusinessResult.Success;
    }
}
