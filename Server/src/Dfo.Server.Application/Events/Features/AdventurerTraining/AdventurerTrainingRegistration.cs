using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class AdventurerTrainingRegistration
{
    internal static IServiceCollection AddAdventurerTraining(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("AdventurerTraining");
        services.TryAddSingleton(provider => new AdventurerTrainingRuleService(section,
            provider.GetRequiredService<Dfo.Server.Abstractions.Content.IDungeonDefinitionSource>(),
            provider.GetRequiredService<Dfo.Server.Abstractions.Inventory.IItemPlacementRuleService>()));
        services.AddManagedEvent<AdventurerTrainingEvent>();
        services.AddManagedEventClearProgress<AdventurerTrainingEvent, AdventurerTrainingClearSubscriber>();
        services.TryAddSingleton<AdventurerTrainingTownNpcRuleService>();
        services.TryAddSingleton<IAdventurerTrainingDomainService, AdventurerTrainingDomainService>();
        services.AddTownAccess<AdventurerTrainingTownAccess>(AdventurerTrainingTownAccess.Rules);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IDungeonEntryRoute, AdventurerTrainingVacationRoute>());
        services.AddNpcShopParticipant<IAdventurerTrainingDomainService>([IAdventurerTrainingDomainService.ShopNpc], [],
            (training, visit, ct) => training.CanAccessShopAsync(visit.Session, visit.NpcId, visit.At, ct));
        services.AddSingleton<INpcShopPriceContribution, AdventurerTrainingCoinPrice>();
        services.AddSingleton<IWorldDropContribution, AdventurerTrainingWorldDrop>();
        services.AddScoped<AdventurerTrainingOnlineTask>();
        services.AddScheduledTask(new(AdventurerTrainingOnlineTask.TaskId,
            new IntervalTaskSchedule(TimeSpan.FromSeconds(30)), typeof(AdventurerTrainingOnlineTask)));
        return services;
    }
}
