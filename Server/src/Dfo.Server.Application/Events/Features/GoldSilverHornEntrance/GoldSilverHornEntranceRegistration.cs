using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class GoldSilverHornEntranceRegistration
{
    internal static IServiceCollection AddGoldSilverHornEntrance(this IServiceCollection services)
    {
        services.AddManagedEvent<GoldSilverHornEntranceEvent>();
        return services;
    }
}
