using Dfo.Server.Abstractions.World;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class SaoTowerEntranceRegistration
{
    internal static IServiceCollection AddSaoTowerEntrance(this IServiceCollection services)
    {
        services.AddManagedEvent<SaoTowerEntranceEvent>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ISaoTowerSeasonSource, SaoTowerEntranceSeason>());
        return services;
    }
}
