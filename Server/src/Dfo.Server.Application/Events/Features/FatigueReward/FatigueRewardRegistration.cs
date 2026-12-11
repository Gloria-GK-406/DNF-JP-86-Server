using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.DomainEvents;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class FatigueRewardRegistration
{
    internal static IServiceCollection AddFatigueReward(this IServiceCollection services)
    {
        services.AddManagedEvent<FatigueRewardEvent>();
        services.TryAddSingleton<FatigueRewardRuleService>();
        services.TryAddSingleton<FatigueRewardDomainService>();
        services.TryAddSingleton<IFatigueRewardDomainService>(sp => sp.GetRequiredService<FatigueRewardDomainService>());
        services.AddRuntimeEventSubscriber<CharacterFatigueSpent, FatigueRewardDomainService>();
        return services;
    }
}
