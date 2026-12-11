using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class EpicRoadEntranceRegistration
{
    internal static IServiceCollection AddEpicRoadEntrance(this IServiceCollection services)
    {
        services.AddManagedEvent<EpicRoadEvent>();
        return services;
    }
}
