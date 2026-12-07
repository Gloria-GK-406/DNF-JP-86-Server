using Dfo.Server.Abstractions.Achievements;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.DomainEvents;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class GrowthSupportRegistration
{
    internal static IServiceCollection AddGrowthSupport(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddManagedEvent<GrowthSupportEvent>();
        services.AddSingleton(new GrowthSupportCapsuleOptions(configuration.GetValue("GrowthSupport:EnableTownNpc", false)));
        services.AddSingleton<IGrowthSupportCapsuleService, GrowthSupportCapsuleService>();
        services.AddDomainSubscriber<CharacterLevelChanged, GrowthSupportLevelSubscriber>(
            "growth-support.level-rewards", DomainEventDeliveryPolicy.Reliable);
        return services;
    }
}
