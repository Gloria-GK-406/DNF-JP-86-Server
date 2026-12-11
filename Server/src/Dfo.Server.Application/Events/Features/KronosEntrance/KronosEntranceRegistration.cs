using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class KronosEntranceRegistration
{
    internal static IServiceCollection AddKronosEntrance(this IServiceCollection services)
    {
        services.AddManagedEvent<KronosEntranceEvent>();
        return services;
    }
}
