using System.Globalization;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Scheduling;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.DomainEvents;
using Dfo.Server.Application.Scheduling;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class EventsRegistration
{
    internal static IServiceCollection AddEvents(this IServiceCollection services)
    {
        services.TryAddSingleton<IEventPeriodRuleService, EventPeriodRuleService>();
        services.TryAddSingleton<ManagedEventConfigurationDomainService>();
        services.TryAddSingleton<EventManagementDomainService>();
        services.TryAddSingleton<IEventManagementDomainService>(sp => sp.GetRequiredService<EventManagementDomainService>());
        services.TryAddSingleton<IEventPlayerProjectionDomainService, EventPlayerProjectionDomainService>();
        services.TryAddSingleton<IGmEventsDomainService, GmEventsDomainService>();

        services.TryAddSingleton<IManagedEventLifecycleDomainService, ManagedEventLifecycleDomainService>();
        services.AddInternalCommandHandler<InitializeManagedEventsCommand, bool, InitializeManagedEventsCommandHandler>();
        services.AddScoped<ManagedEventLifecycleTask>();
        services.AddScheduledTask(new("activity.reconciliation", new IntervalTaskSchedule(TimeSpan.FromMinutes(1)), typeof(ManagedEventLifecycleTask))
        { MissedRun = ScheduledTaskMissedRunPolicy.RunOnce });

        services.AddDomainEvent<ManagedEventActivationChanged>("activity.activation-changed", 1);
        services.AddDomainSubscriber<ManagedEventActivationChanged, EventsActivationNotificationSubscriber>(
            "activity.activation-refresh", DomainEventDeliveryPolicy.LiveOnly,
            fact => fact.EventId.ToString(CultureInfo.InvariantCulture));
        services.AddDomainEvent<ManagedEventConfigurationChanged>("activity.configuration-changed", 1);
        services.AddDomainSubscriber<ManagedEventConfigurationChanged, EventsConfigurationNotificationSubscriber>(
            "activity.refresh", DomainEventDeliveryPolicy.LiveOnly,
            fact => fact.EventId.ToString(CultureInfo.InvariantCulture));
        return services;
    }
}
