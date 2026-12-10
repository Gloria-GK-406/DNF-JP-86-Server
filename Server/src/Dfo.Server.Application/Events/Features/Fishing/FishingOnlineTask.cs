using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Scheduling;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Scheduling;

namespace Dfo.Server.Application.Events;

internal sealed class FishingOnlineTask(FishingRuleService rules, ISelectedSessionSnapshotQuery online,
    IOnlineUserQueryDomainService users, IEventManagementDomainService events, IFishingDomainService fishing,
    ICommandWorkUnits units, ICommandProjections projections, TimeProvider clock) : IScheduledGameplayTask
{
    internal const string TaskId = "fishing.online";

    public async ValueTask<ScheduledTaskBusinessResult> RunAsync(CommandExecutionContext execution, ScheduledTaskContext scheduled,
        CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (!rules.Native || !await events.IsOpenAsync<FishingEvent>(now, ct).ConfigureAwait(false))
            return ScheduledTaskBusinessResult.Success;
        foreach (var session in online.Snapshot())
        {
            var changed = await units.WriteAsync(execution, new(TaskId, [ScheduledSessionRecipient.Capture(session, users)]),
                (_, token) => fishing.SampleOnlineAsync(session, now, token), ct).ConfigureAwait(false);
            if (changed)
                await projections.ProjectAsync(new NotificationAudience.TheseSessions([session]),
                    new EventsChanged(new EventRefreshReason.EventSignal(FishingEvent.Definition.EventId, "online")), ct)
                    .ConfigureAwait(false);
        }
        return ScheduledTaskBusinessResult.Success;
    }
}