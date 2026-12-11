using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.DomainEvents;
using Dfo.Server.Application.Execution;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class JoustRegistration
{
    internal static IServiceCollection AddJoust(this IServiceCollection services)
    {
        services.AddManagedEvent<JoustEvent>();
        services.TryAddSingleton<IJoustRuleService, JoustRuleService>();
        services.TryAddSingleton<JoustDomainService>();
        services.TryAddSingleton<IJoustDomainService>(sp => sp.GetRequiredService<JoustDomainService>());
        services.TryAddSingleton<IJoustProjectionDomainService>(sp => sp.GetRequiredService<JoustDomainService>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<Dfo.Server.Abstractions.Effects.IManagedEventReplayParticipant, JoustReplayParticipant>());
        services.TryAddSingleton<IGmJoustDomainService, GmJoustDomainService>();
        services.TryAddSingleton<IJoustMaintenanceDomainService, JoustMaintenanceDomainService>();
        services.AddRuntimeEventSubscriber<JoustLifecycleChanged, JoustLifecycleNotificationSubscriber>();
        services.AddTypedGameplayTimer<JoustMaintenanceService>();
        services.AddInternalCommandHandler<MaintainJoustCommand, bool, MaintainJoustCommandHandler>();
        return services;
    }
}
