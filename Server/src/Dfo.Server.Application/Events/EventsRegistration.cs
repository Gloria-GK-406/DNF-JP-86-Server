using Dfo.Server.Abstractions.World;
using System.Globalization;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Scheduling;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.DomainEvents;
using Dfo.Server.Application.Scheduling;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class EventsRegistration
{
    internal static IServiceCollection AddEvents(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(new ManagedEventDeploymentSwitches(configuration));
        services.TryAddSingleton<ManagedEventTownNpcRuleService>();
        services.TryAddSingleton<IActivityTownNpcDomainService, ManagedEventTownNpcDomainService>();
        services.TryAddSingleton<IEventPeriodRuleService, EventPeriodRuleService>();
        services.TryAddSingleton<ManagedEventConfigurationDomainService>();
        services.TryAddSingleton<EventManagementDomainService>();
        services.TryAddSingleton<IEventManagementDomainService>(sp => sp.GetRequiredService<EventManagementDomainService>());
        services.TryAddSingleton<IContentGate, ManagedContentGate>();
        services.TryAddSingleton<IEventPlayerProjectionDomainService, EventPlayerProjectionDomainService>();
        services.TryAddSingleton<IGmEventsDomainService, GmEventsDomainService>();

        services.TryAddSingleton<IManagedEventLifecycleDomainService, ManagedEventLifecycleDomainService>();
        services.AddInternalCommandHandler<InitializeManagedEventsCommand, bool, InitializeManagedEventsCommandHandler>();
        services.AddScoped<ManagedEventLifecycleTask>();
        services.AddScheduledTask(new("managed-event.reconciliation", new IntervalTaskSchedule(TimeSpan.FromMinutes(1)), typeof(ManagedEventLifecycleTask))
        { MissedRun = ScheduledTaskMissedRunPolicy.RunOnce });

        services.AddDomainEvent<ManagedEventActivationChanged>("managed-event.activation-changed", 1);
        services.AddDomainSubscriber<ManagedEventActivationChanged, ManagedEventActivationNotificationSubscriber>(
            "managed-event.activation-refresh", DomainEventDeliveryPolicy.LiveOnly,
            fact => fact.EventId.ToString(CultureInfo.InvariantCulture));
        services.AddDomainEvent<ManagedEventConfigurationChanged>("managed-event.configuration-changed", 1);
        services.AddDomainSubscriber<ManagedEventConfigurationChanged, ManagedEventConfigurationNotificationSubscriber>(
            "managed-event.refresh", DomainEventDeliveryPolicy.LiveOnly,
            fact => fact.EventId.ToString(CultureInfo.InvariantCulture));
        services.AddDomainEvent<ManagedEventProgressChanged>("managed-event.progress-changed", 1);
        services.AddDomainSubscriber<ManagedEventProgressChanged, ManagedEventProgressNotificationSubscriber>(
            "managed-event.progress-refresh", DomainEventDeliveryPolicy.LiveOnly,
            fact => FormattableString.Invariant($"{fact.Character.Value}:{fact.EventId}:{fact.Kind}"));
        return services;
    }
}
