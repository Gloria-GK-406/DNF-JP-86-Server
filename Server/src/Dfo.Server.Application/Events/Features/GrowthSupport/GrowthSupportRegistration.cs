using Dfo.Server.Abstractions.Achievements;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.DomainEvents;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Application.Inventory;

namespace Dfo.Server.Application.Events;

internal static class GrowthSupportRegistration
{
    internal static IServiceCollection AddGrowthSupport(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddManagedEvent<GrowthSupportEvent>();
        services.AddSingleton(new GrowthSupportCapsuleOptions(configuration.GetValue("GrowthSupport:EnableTownNpc", false)));
        var dungeonId = configuration.GetValue<int>("GrowthSupport:PlacementTestDungeonId");
        services.AddSingleton(new GrowthSupportPlacementTestOptions(dungeonId,
            configuration.GetValue<int>("GrowthSupport:PlacementTestMapId"),
            configuration.GetValue("GrowthSupport:PlacementTestX", 420),
            configuration.GetValue("GrowthSupport:PlacementTestY", 220)));
        services.AddSingleton<GrowthSupportRescueRuleService>();
        services.AddSingleton<GrowthSupportRescueQuest>();
        if (dungeonId > 0)
        {
            services.AddSingleton<GrowthSupportCapsulePlacementRuleService>();
            services.AddSingleton<IDungeonPlacementRule, GrowthSupportCapsulePlacementDomainService>();
        }
        services.AddSingleton<GrowthSupportCapsuleRuleService>();
        services.AddSingleton<GrowthSupportLevelRewardRuleService>();
        services.AddSingleton<IGrowthSupportCapsuleDomainService, GrowthSupportCapsuleDomainService>();
        services.AddNpcShopParticipant<IGrowthSupportCapsuleDomainService>([GrowthSupportEvent.Guide.Position.NpcId], [],
            (capsules, visit, ct) => capsules.CanAccessShopAsync(visit.Session, visit.NpcId, visit.At, ct));
        services.AddSingleton<GrowthSupportTownNpcRuleService>();
        services.AddDomainSubscriber<CharacterLevelChanged, GrowthSupportLevelSubscriber>(
            "growth-support.level-rewards", DomainEventDeliveryPolicy.Reliable);
        return services;
    }
}
