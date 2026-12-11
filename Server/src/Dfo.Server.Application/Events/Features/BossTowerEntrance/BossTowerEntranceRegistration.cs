using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class BossTowerEntranceRegistration
{
    internal static IServiceCollection AddBossTowerEntrance(this IServiceCollection services)
    {
        services.AddManagedEvent<BossTowerEntranceEvent>();
        return services;
    }
}
