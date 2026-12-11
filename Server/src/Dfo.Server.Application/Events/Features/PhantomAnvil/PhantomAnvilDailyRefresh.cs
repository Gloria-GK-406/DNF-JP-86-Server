using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Scheduling;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Scheduling;

namespace Dfo.Server.Application.Events;

internal sealed class PhantomAnvilDailyRefresh(ISelectedSessionSnapshotQuery sessions, IEventManagementDomainService events,
    ICommandProjections projections, TimeProvider clock) : IScheduledGameplayTask
{
    internal const string TaskId = "phantom-anvil.daily-refresh";

    public async ValueTask<ScheduledTaskBusinessResult> RunAsync(CommandExecutionContext context, ScheduledTaskContext scheduled,
        CancellationToken ct)
    {
        var online = sessions.Snapshot();
        if (online.Count > 0 && await events.IsOpenAsync<PhantomAnvilEvent>(clock.GetUtcNow(), ct))
            await projections.ProjectAsync(new NotificationAudience.TheseSessions(online),
                new EventsChanged(new EventRefreshReason.EventSignal(PhantomAnvilEvent.Definition.EventId, EventRefreshReason.EventSignal.DayResetKind)), ct);
        return ScheduledTaskBusinessResult.Success;
    }
}
