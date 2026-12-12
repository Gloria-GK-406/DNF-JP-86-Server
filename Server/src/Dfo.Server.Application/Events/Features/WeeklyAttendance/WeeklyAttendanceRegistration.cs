using Dfo.Server.Abstractions.Events;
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
        services.AddManagedEventClearProgress<WeeklyAttendanceEvent, WeeklyAttendanceClearSubscriber>();
        return services;
    }
}
