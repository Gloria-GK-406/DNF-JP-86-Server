using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class ThreeKingdomsEntranceRegistration
{
    internal static IServiceCollection AddThreeKingdomsEntrance(this IServiceCollection services)
    {
        services.AddManagedEvent<ThreeKingdomsEntranceEvent>();
        return services;
    }
}
