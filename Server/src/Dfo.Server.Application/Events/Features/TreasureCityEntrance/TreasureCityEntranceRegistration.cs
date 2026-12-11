using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class TreasureCityEntranceRegistration
{
    internal static IServiceCollection AddTreasureCityEntrance(this IServiceCollection services)
    {
        services.AddManagedEvent<TreasureCityEvent>();
        return services;
    }
}
