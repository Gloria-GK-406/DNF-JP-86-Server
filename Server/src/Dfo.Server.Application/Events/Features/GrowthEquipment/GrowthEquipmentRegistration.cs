using System.Text.Json;
using System.Text.Json.Serialization;
using Dfo.Server.Abstractions.Achievements;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.DomainEvents;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class GrowthEquipmentRegistration
{
    internal static IServiceCollection AddGrowthEquipment(this IServiceCollection services)
    {
        services.TryAddSingleton<GrowthEquipmentRuleService>();
        services.AddManagedEvent<GrowthEquipmentEvent>();
        services.AddManagedEventClearProgress<GrowthEquipmentEvent, GrowthEquipmentClearSubscriber>();
        services.TryAddSingleton<IGrowthEquipmentDomainService, GrowthEquipmentDomainService>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IPackageOpeningParticipant, GrowthEquipmentOpeningParticipant>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IEquipmentReinforcementParticipant, GrowthEquipmentReinforcement>());
        services.AddDomainSubscriber<CharacterLevelChanged, GrowthEquipmentLevelSubscriber>(
            "growth-equipment.level", DomainEventDeliveryPolicy.Reliable);
        services.AddDomainEvent<GrowthEquipmentScoreChanged>("growth-equipment.score-changed", 1);
        services.AddDomainSubscriber<GrowthEquipmentScoreChanged, GrowthEquipmentScoreNotificationSubscriber>(
            "growth-equipment.score-notification", DomainEventDeliveryPolicy.LiveOnly);
        return services;
    }
}
