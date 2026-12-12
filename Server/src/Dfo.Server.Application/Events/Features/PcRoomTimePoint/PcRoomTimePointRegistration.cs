using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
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

internal static class PcRoomTimePointRegistration
{
    internal static IServiceCollection AddPcRoomTimePoint(this IServiceCollection services)
    {
        services.AddManagedEvent<PcRoomTimePointEvent>();
        services.TryAddSingleton<PcRoomTimePointRuleService>();
        services.TryAddSingleton<IPcRoomTimePointEligibility>(sp => sp.GetRequiredService<PcRoomTimePointRuleService>());
        services.TryAddSingleton<PcRoomTimePointDomainService>();
        services.TryAddSingleton<IPcRoomTimePointDomainService>(sp => sp.GetRequiredService<PcRoomTimePointDomainService>());
        services.AddSessionDepartureParticipant<PcRoomTimePointDeparture>();
        services.AddScoped<PcRoomTimePointTick>();
        services.AddScheduledTask(new(PcRoomTimePointTick.TaskId, new IntervalTaskSchedule(TimeSpan.FromMinutes(1)), typeof(PcRoomTimePointTick))
        { MissedRun = ScheduledTaskMissedRunPolicy.RunOnce });
        return services;
    }
}
