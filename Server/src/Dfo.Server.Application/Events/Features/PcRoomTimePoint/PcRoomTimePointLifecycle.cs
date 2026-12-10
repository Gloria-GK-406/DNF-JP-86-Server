using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Scheduling;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Application.Sessions.Lifecycle;
using Dfo.Server.Data.World;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

public sealed record PcRoomTimePointUpdated(SelectedSessionIdentity Session, PcRoomTimePointState State)
    : INotification<PcRoomTimePointUpdated>;

internal sealed class PcRoomTimePointDeparture(IPcRoomTimePointDomainService activity, TimeProvider clock)
    : ISessionDepartureParticipant
{
    public SessionDepartureSlot Slot => SessionDepartureSlots.GeneralDurable;

    public ValueTask<ISessionDepartureAction?> CaptureAsync(SessionDepartureCapture capture, CancellationToken ct) =>
        ValueTask.FromResult<ISessionDepartureAction?>(activity.DepartureInterval(capture.Session, clock.GetUtcNow()) is { } interval
            ? new Flush(activity, interval.Start, interval.End) : null);

    private sealed class Flush(IPcRoomTimePointDomainService activity, DateTimeOffset from, DateTimeOffset until)
        : ISessionDepartureAction
    {
        public ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken ct) =>
            activity.DepartAsync(context.Session.AccountId, from, until, ct);
    }
}

internal sealed class PcRoomTimePointTick(ISelectedSessionSnapshotQuery online, ISelectedSessionDomainService sessions,
    IOnlineUserQueryDomainService users,
    IPcRoomTimePointEligibility eligibility, IPcRoomTimePointDomainService activity, ICommandWorkUnits units,
    ICommandProjections projections) : IScheduledGameplayTask
{
    internal const string TaskId = "activity.pcroom-time-point";

    public async ValueTask<ScheduledTaskBusinessResult> RunAsync(CommandExecutionContext execution,
        ScheduledTaskContext scheduled, CancellationToken ct)
    {
        foreach (var session in online.Snapshot())
        {
            if (!eligibility.IsEligible(session.AccountId) || !sessions.IsInWorld(session)) continue;
            var result = await units.WriteAsync(execution, new(TaskId, [ScheduledSessionRecipient.Capture(session, users)]),
                (_, token) => activity.ProcessAsync(session, scheduled.StartedAt, new(PcRoomTimePointAction.Query, 0), token), ct);
            if (result.State is { } state)
                await projections.ProjectAsync(new NotificationAudience.TheseSessions([session]), new PcRoomTimePointUpdated(session, state), ct);
        }
        return ScheduledTaskBusinessResult.Success;
    }
}

internal static class PcRoomTimePointRegistration
{
    internal static void AddPcRoomTimePoint(this IServiceCollection services)
    {
        services.AddManagedEvent<PcRoomTimePointEvent>();
        services.TryAddSingleton<PcRoomTimePointRuleService>();
        services.TryAddSingleton<IPcRoomTimePointEligibility>(sp => sp.GetRequiredService<PcRoomTimePointRuleService>());
        services.TryAddSingleton<PcRoomTimePointDomainService>();
        services.TryAddSingleton<IPcRoomTimePointDomainService>(sp => sp.GetRequiredService<PcRoomTimePointDomainService>());
        services.AddSingleton<IEventInfoEntryDomainService>(sp => sp.GetRequiredService<PcRoomTimePointDomainService>());
        services.AddSessionDepartureParticipant<PcRoomTimePointDeparture>();
        services.AddScoped<PcRoomTimePointTick>();
        services.AddScheduledTask(new(PcRoomTimePointTick.TaskId, new IntervalTaskSchedule(TimeSpan.FromMinutes(1)), typeof(PcRoomTimePointTick))
        { MissedRun = ScheduledTaskMissedRunPolicy.RunOnce });
    }
}
