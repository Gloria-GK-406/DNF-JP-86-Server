using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class HalloweenTrainEntranceRegistration
{
    internal static IServiceCollection AddHalloweenTrainEntrance(this IServiceCollection services)
    {
        services.AddManagedEvent<HalloweenTrainEvent>();
        return services;
    }
}
