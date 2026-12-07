using Dfo.Server.Abstractions.Events;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class SeriaDecorationRegistration
{
    internal static IServiceCollection AddSeriaDecoration(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddManagedEvent<SeriaDecorationEvent>();
        services.TryAddSingleton(SeriaDecorationOptions.Read(configuration));
        services.TryAddSingleton<ISeriaDecorationDomainService, SeriaDecorationDomainService>();
        return services;
    }
}
