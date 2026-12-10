using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.DomainEvents;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class WeeklyAttendanceRegistration
{
    internal static IServiceCollection AddWeeklyAttendance(this IServiceCollection services)
    {
        services.AddManagedEvent<WeeklyAttendanceEvent>();
        services.TryAddSingleton<IWeeklyAttendanceRuleService, WeeklyAttendanceRuleService>();
        services.TryAddSingleton<IWeeklyAttendanceDomainService, WeeklyAttendanceDomainService>();
        services.TryAddSingleton<IGmWeeklyAttendanceDomainService, GmWeeklyAttendanceDomainService>();
        services.AddDomainSubscriber<DungeonClearSettled, WeeklyAttendanceClearSubscriber>("weekly-attendance.dungeon-clear",
            DomainEventDeliveryPolicy.Reliable);
        return services;
    }
}
