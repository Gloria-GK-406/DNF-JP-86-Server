using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Application.World;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class TerraRaceEntranceRegistration
{
    internal static IServiceCollection AddTerraRaceEntrance(this IServiceCollection services)
    {
        services.AddManagedEvent<TerraRaceEvent>();
        services.AddScoped<DailyDungeonEntryRefresh<TerraRaceEvent>>();
        services.AddScheduledTaskFactory(sp => new("terra-race.daily-refresh",
            new DailyResetTaskSchedule(sp.GetRequiredService<IDailyResetRuleService>()), typeof(DailyDungeonEntryRefresh<TerraRaceEvent>)));
        return services;
    }
}
