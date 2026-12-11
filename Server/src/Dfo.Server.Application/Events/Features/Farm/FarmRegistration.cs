using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class FarmRegistration
{
    internal static IServiceCollection AddFarm(this IServiceCollection services)
    {
        services.AddManagedEvent<FarmEvent>();
        services.TryAddSingleton<FarmRuleService>();
        services.TryAddSingleton<FarmTownNpcRuleService>();
        services.TryAddSingleton<IFarmDomainService, FarmDomainService>();
        services.AddNpcShopParticipant<IFarmDomainService>([FarmEvent.ShopNpcId], [],
            (farm, visit, ct) => farm.CanAccessShopAsync(visit.Session, visit.NpcId, visit.At, ct));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IDungeonClearRewardContribution, FarmClearReward>());
        services.AddTownAccess<FarmTownAccess>(FarmTownAccess.Rules);
        return services;
    }
}
