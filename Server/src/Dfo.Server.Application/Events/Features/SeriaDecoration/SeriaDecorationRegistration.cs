using Dfo.Server.Abstractions.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class SeriaDecorationRegistration
{
    internal static IServiceCollection AddSeriaDecoration(this IServiceCollection services)
    {
        services.TryAddSingleton<SeriaDecorationRuleService>();
        services.AddManagedEvent<SeriaDecorationEvent>();
        services.TryAddSingleton<ISeriaDecorationDomainService, SeriaDecorationDomainService>();
        return services;
    }
}
