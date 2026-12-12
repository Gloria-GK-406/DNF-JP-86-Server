using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class GothicPartyEntranceRegistration
{
    internal static IServiceCollection AddGothicPartyEntrance(this IServiceCollection services)
    {
        services.AddManagedEvent<GothicPartyEntranceEvent>();
        return services;
    }
}
