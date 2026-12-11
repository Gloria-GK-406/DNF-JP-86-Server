using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal static class SnorkelingShopRegistration
{
    /// <summary>
    /// The snorkeling merchant's shop: open in its shop areas while the event runs, refusing out-of-sequence purchases,
    /// with its purchase limits counted per season phase.
    /// </summary>
    internal static IServiceCollection AddSnorkelingShop(this IServiceCollection services)
    {
        services.AddNpcShopParticipant<ISnorkelingDomainService>([SnorkelingContent.NpcId], [],
            (snorkeling, visit, ct) => snorkeling.CanAccessShopAsync(visit.Session, visit.NpcId, visit.At, ct),
            refusesStaleRequests: true);
        services.AddSingleton<INpcShopCounterScope, SnorkelingPurchaseCounterScope>();
        return services;
    }
}

internal sealed class SnorkelingPurchaseCounterScope(ISnorkelingDomainService snorkeling) : INpcShopCounterScope
{
    public int NpcId => SnorkelingContent.NpcId;

    public ValueTask<NpcShopPurchaseKey> ScopeAsync(NpcShopPurchaseKey key, CancellationToken ct) =>
        snorkeling.ScopePurchaseCounterAsync(key, ct);
}
