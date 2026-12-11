using Dfo.Server.Abstractions.Benefits;
using Dfo.Server.Application.GameplayParameters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class DropRateRegistration
{
    internal static IServiceCollection AddDropRate(this IServiceCollection services)
    {
        services.AddManagedEvent<DropRateEvent>();
        services.TryAddSingleton<DropRateRuleService>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IGameplayBenefitSource<GlobalDropBenefitContext>, DropRateBenefits>());
        return services;
    }
}
