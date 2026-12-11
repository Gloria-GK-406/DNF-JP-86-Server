using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class SealedTreasureEntranceRegistration
{
    internal static IServiceCollection AddSealedTreasureEntrance(this IServiceCollection services)
    {
        services.AddManagedEvent<SealedTreasureEntranceEvent>();
        return services;
    }
}
