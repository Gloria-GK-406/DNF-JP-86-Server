using Dfo.Server.Abstractions.Achievements;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Application.DomainEvents;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class GrowthSupportRegistration
{
    internal static IServiceCollection AddGrowthSupport(this IServiceCollection services)
    {
        services.AddManagedEvent<GrowthSupportEvent>();
        services.AddDomainSubscriber<CharacterLevelChanged, GrowthSupportLevelSubscriber>(
            "growth-support.level-rewards", DomainEventDeliveryPolicy.Reliable);
        return services;
    }
}
