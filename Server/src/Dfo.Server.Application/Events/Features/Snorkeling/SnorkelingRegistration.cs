using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events;

internal static class SnorkelingRegistration
{
    internal static IServiceCollection AddSnorkeling(this IServiceCollection services)
    {
        services.TryAddSingleton<SnorkelingRuleService>();
        services.AddManagedEvent<SnorkelingEvent>();
        services.TryAddSingleton<ISnorkelingDomainService, SnorkelingDomainService>();
        // The merchant's shop opens in its shop areas while the event runs, refuses out-of-sequence purchases,
        // and counts purchase limits per season phase.
        services.AddNpcShopParticipant<ISnorkelingDomainService>([SnorkelingContent.NpcId], [],
            (snorkeling, visit, ct) => snorkeling.CanAccessShopAsync(visit.Session, visit.NpcId, visit.At, ct),
            refusesStaleRequests: true);
        services.AddSingleton<INpcShopCounterScope, SnorkelingPurchaseCounterScope>();
        services.AddManagedEventClearProgress<SnorkelingEvent, SnorkelingClearSubscriber>();
        return services;
    }
}
