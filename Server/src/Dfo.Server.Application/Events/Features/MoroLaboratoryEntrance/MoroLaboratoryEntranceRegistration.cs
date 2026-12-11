using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class MoroLaboratoryEntranceRegistration
{
    internal static IServiceCollection AddMoroLaboratoryEntrance(this IServiceCollection services)
    {
        services.AddManagedEvent<MoroLaboratoryEvent>();
        return services;
    }
}
