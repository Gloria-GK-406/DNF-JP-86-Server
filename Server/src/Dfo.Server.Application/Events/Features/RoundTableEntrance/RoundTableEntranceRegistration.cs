using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class RoundTableEntranceRegistration
{
    internal static IServiceCollection AddRoundTableEntrance(this IServiceCollection services)
    {
        services.AddManagedEvent<RoundTableEntranceEvent>();
        return services;
    }
}
