using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class HerasEntranceRegistration
{
    internal static IServiceCollection AddHerasEntrance(this IServiceCollection services)
    {
        services.AddManagedEvent<HerasEntranceEvent>();
        return services;
    }
}
