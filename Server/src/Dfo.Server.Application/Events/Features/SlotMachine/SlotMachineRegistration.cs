using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class SlotMachineRegistration
{
    internal static IServiceCollection AddSlotMachine(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(provider => new SlotMachineRuleService(configuration.GetSection("SlotMachine"),
            provider.GetRequiredService<IItemPlacementRuleService>(), provider.GetRequiredService<IDungeonDefinitionSource>()));
        services.AddManagedEvent<SlotMachineEvent>();
        services.AddManagedEventClearProgress<SlotMachineEvent, SlotMachineClearSubscriber>();
        services.TryAddSingleton<SlotMachineTownNpcRuleService>();
        services.TryAddSingleton<ISlotMachineDomainService, SlotMachineDomainService>();
        return services;
    }
}
