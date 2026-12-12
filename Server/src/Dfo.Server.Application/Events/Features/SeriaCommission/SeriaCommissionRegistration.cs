using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class SeriaCommissionRegistration
{
    internal static IServiceCollection AddSeriaCommission(this IServiceCollection services)
    {
        services.AddManagedEvent<SeriaCommissionEvent>();
        services.AddManagedEventClearProgress<SeriaCommissionEvent, SeriaCommissionClearSubscriber>();
        services.TryAddSingleton<SeriaCommissionRuleService>();
        services.TryAddSingleton<ISeriaCommissionDomainService, SeriaCommissionDomainService>();
        return services;
    }
}
