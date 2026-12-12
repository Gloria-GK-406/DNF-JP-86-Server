using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.Scheduling;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class PhantomAnvilRegistration
{
    internal static IServiceCollection AddPhantomAnvil(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(provider => new PhantomAnvilRuleService(configuration.GetSection("PhantomAnvil"),
            provider.GetRequiredService<IPhantomAnvilContentSource>(), provider.GetRequiredService<ITownDefinitionSource>()));
        services.TryAddSingleton<IPhantomAnvilDomainService, PhantomAnvilDomainService>();
        services.AddManagedEvent<PhantomAnvilEvent>();
        services.AddNpcTeleportDestination<PhantomAnvilTeleportDestination>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IEquipmentReinforcementParticipant, PhantomAnvilReinforcement>());
        services.AddScoped<PhantomAnvilDailyRefresh>();
        services.AddScheduledTaskFactory(sp => new(PhantomAnvilDailyRefresh.TaskId,
            new DailyResetTaskSchedule(sp.GetRequiredService<IDailyResetRuleService>()), typeof(PhantomAnvilDailyRefresh)));
        return services;
    }
}
