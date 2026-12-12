using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Events;

internal sealed class SnorkelingPurchaseCounterScope(ISnorkelingDomainService snorkeling) : INpcShopCounterScope
{
    public int NpcId => SnorkelingContent.NpcId;

    public ValueTask<NpcShopPurchaseKey> ScopeAsync(NpcShopPurchaseKey key, CancellationToken ct) =>
        snorkeling.ScopePurchaseCounterAsync(key, ct);
}
