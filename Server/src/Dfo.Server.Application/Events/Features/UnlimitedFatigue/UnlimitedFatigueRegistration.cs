using Dfo.Server.Abstractions.Characters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class UnlimitedFatigueRegistration
{
    internal static IServiceCollection AddUnlimitedFatigue(this IServiceCollection services)
    {
        services.AddManagedEvent<UnlimitedFatigueEvent>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IFatigueConsumptionWaiver, UnlimitedFatigueWaiver>());
        return services;
    }
}
