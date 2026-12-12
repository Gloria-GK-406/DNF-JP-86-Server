using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class DailyAttendanceRegistration
{
    internal static IServiceCollection AddDailyAttendance(this IServiceCollection services)
    {
        services.AddManagedEvent<DailyAttendanceEvent>();
        services.TryAddSingleton<DailyAttendanceRuleService>();
        services.TryAddSingleton<IDailyAttendanceDomainService, DailyAttendanceDomainService>();
        services.AddManagedEventClearProgress<DailyAttendanceEvent, DailyAttendanceClearSubscriber>();
        return services;
    }
}
