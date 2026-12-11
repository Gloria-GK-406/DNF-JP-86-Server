using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class TauKingdomEntranceRegistration
{
    internal static IServiceCollection AddTauKingdomEntrance(this IServiceCollection services)
    {
        services.AddManagedEvent<TauKingdomEntranceEvent>();
        return services;
    }
}
