using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Application.World;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class YundyRunEntranceRegistration
{
    internal static IServiceCollection AddYundyRunEntrance(this IServiceCollection services, bool dailyRefresh)
    {
        services.AddManagedEvent<YundyRunEvent>();
        if (dailyRefresh)
        {
            services.AddScoped<DailyDungeonEntryRefresh<YundyRunEvent>>();
            services.AddScheduledTaskFactory(sp => new("yundy-run.daily-refresh",
                new DailyResetTaskSchedule(sp.GetRequiredService<IDailyResetRuleService>()), typeof(DailyDungeonEntryRefresh<YundyRunEvent>)));
        }
        return services;
    }
}
