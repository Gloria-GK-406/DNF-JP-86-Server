using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class GuardianAltarEntranceRegistration
{
    internal static IServiceCollection AddGuardianAltarEntrance(this IServiceCollection services)
    {
        services.AddManagedEvent<GuardianAltarEntranceEvent>();
        return services;
    }
}
