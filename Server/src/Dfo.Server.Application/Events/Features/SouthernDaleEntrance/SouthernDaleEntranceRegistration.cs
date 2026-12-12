using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class SouthernDaleEntranceRegistration
{
    internal static IServiceCollection AddSouthernDaleEntrance(this IServiceCollection services)
    {
        services.AddManagedEvent<SouthernDaleEntranceEvent>();
        return services;
    }
}
