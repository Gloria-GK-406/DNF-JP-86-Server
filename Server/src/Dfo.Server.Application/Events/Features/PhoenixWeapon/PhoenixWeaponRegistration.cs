using System.Text.Json;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.DomainEvents;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class PhoenixWeaponRegistration
{
    internal static IServiceCollection AddPhoenixWeapon(this IServiceCollection services)
    {
        services.AddManagedEvent<PhoenixWeaponEvent>();
        services.AddManagedEventClearProgress<PhoenixWeaponEvent, PhoenixWeaponClearSubscriber>();
        services.AddDomainSubscriber<EquipmentReinforced, PhoenixWeaponReinforcementSubscriber>(
            $"{PhoenixWeaponEvent.Definition.TypeKey}.equipment-reinforced", DomainEventDeliveryPolicy.Reliable);
        services.AddSingleton<PhoenixWeaponRuleService>();
        services.AddSingleton<IPhoenixWeaponDomainService, PhoenixWeaponDomainService>();
        services.AddSingleton<IPackageOpeningParticipant, PhoenixStarterOpeningParticipant>();
        return services;
    }
}
