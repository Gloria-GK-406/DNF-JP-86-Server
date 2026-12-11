using System.Text.Json;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class PairPuzzleRegistration
{
    internal static IServiceCollection AddPairPuzzle(this IServiceCollection services)
    {
        services.AddManagedEvent<PairPuzzleEvent>();
        services.AddSingleton<PairPuzzleRuleService>();
        services.AddSingleton<IPairPuzzleDomainService, PairPuzzleDomainService>();
        services.AddManagedEventClearProgress<PairPuzzleEvent, PairPuzzleClearSubscriber>();
        services.AddScoped<PairPuzzleDailyRefresh>();
        services.AddScheduledTaskFactory(sp => new(PairPuzzleDailyRefresh.TaskId,
            new DailyResetTaskSchedule(sp.GetRequiredService<IDailyResetRuleService>()), typeof(PairPuzzleDailyRefresh)));
        return services;
    }
}
