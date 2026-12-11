using System.Collections.Frozen;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Data.World;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Application.Inventory;

/// <summary>One visit to an NPC shop. <see cref="ShopId"/> is null when the client asks for purchase counts, which name no shop.</summary>
internal readonly record struct NpcShopVisit(SelectedSessionIdentity Session, int NpcId, int? ShopId, DateTimeOffset At);

/// <summary>
/// Admission for the shops a feature owns. A visit reaches every participant that owns its NPC or its shop, and each
/// of them must admit it; purchases and purchase-count queries ask the same participants.
/// </summary>
internal interface INpcShopParticipant
{
    IReadOnlyCollection<int> NpcIds { get; }
    IReadOnlyCollection<int> ShopIds { get; }

    /// <summary>Purchases from these NPCs refuse a request the transport saw out of sequence.</summary>
    bool RefusesStaleRequests => false;

    ValueTask<bool> AdmitsAsync(NpcShopVisit visit, CancellationToken ct);
}

/// <summary>Narrows the purchase-limit counter of one NPC's items, for example to the current season.</summary>
internal interface INpcShopCounterScope
{
    int NpcId { get; }

    ValueTask<NpcShopPurchaseKey> ScopeAsync(NpcShopPurchaseKey key, CancellationToken ct);
}

/// <summary>Lets one shop accept a second item in place of a listed material.</summary>
internal interface INpcShopPriceContribution
{
    int NpcId { get; }
    int ShopId { get; }

    int? AlternativeMaterial(int materialItemId);
}

/// <summary>Routes shop visits to their registered owners. Every key belongs to one registration; a second one fails at construction.</summary>
internal sealed class NpcShopParticipants
{
    private readonly FrozenDictionary<int, INpcShopParticipant> byNpc;
    private readonly FrozenDictionary<int, INpcShopParticipant> byShop;
    private readonly FrozenDictionary<int, INpcShopCounterScope> scopes;
    private readonly FrozenDictionary<(int NpcId, int ShopId), INpcShopPriceContribution> prices;

    public NpcShopParticipants(IEnumerable<INpcShopParticipant> participants, IEnumerable<INpcShopCounterScope> counterScopes,
        IEnumerable<INpcShopPriceContribution> priceContributions)
    {
        var all = participants.ToArray();
        byNpc = Index(all.SelectMany(participant => participant.NpcIds.Select(id => (id, participant))), "NPC");
        byShop = Index(all.SelectMany(participant => participant.ShopIds.Select(id => (id, participant))), "shop");
        scopes = Index(counterScopes.Select(scope => (scope.NpcId, scope)), "purchase counter NPC");
        prices = Index(priceContributions.Select(price => ((price.NpcId, price.ShopId), price)), "price NPC and shop");
    }

    public async ValueTask<bool> AdmitsAsync(NpcShopVisit visit, CancellationToken ct)
    {
        var byNpcOwner = byNpc.GetValueOrDefault(visit.NpcId);
        if (byNpcOwner is not null && !await byNpcOwner.AdmitsAsync(visit, ct).ConfigureAwait(false))
            return false;
        return visit.ShopId is not { } shopId || byShop.GetValueOrDefault(shopId) is not { } byShopOwner
            || ReferenceEquals(byShopOwner, byNpcOwner) || await byShopOwner.AdmitsAsync(visit, ct).ConfigureAwait(false);
    }

    public bool RefusesStaleRequests(int npcId) => byNpc.GetValueOrDefault(npcId)?.RefusesStaleRequests is true;

    public ValueTask<NpcShopPurchaseKey> ScopeAsync(NpcShopPurchaseKey key, CancellationToken ct) =>
        scopes.TryGetValue(key.NpcId, out var scope) ? scope.ScopeAsync(key, ct) : ValueTask.FromResult(key);

    public int? AlternativeMaterial(int npcId, int shopId, int materialItemId) =>
        prices.TryGetValue((npcId, shopId), out var price) ? price.AlternativeMaterial(materialItemId) : null;

    private static FrozenDictionary<TKey, TValue> Index<TKey, TValue>(IEnumerable<(TKey Key, TValue Value)> entries, string kind)
        where TKey : notnull
    {
        var index = new Dictionary<TKey, TValue>();
        foreach (var (key, value) in entries)
            if (!index.TryAdd(key, value))
                throw new InvalidOperationException(
                    $"NPC shop {kind} {key} is registered by both {index[key]} and {value}.");
        return index.ToFrozenDictionary();
    }
}

internal static class NpcShopParticipantRegistration
{
    /// <summary>Registers <typeparamref name="TOwner"/>'s admission for the given NPCs and shops.</summary>
    internal static IServiceCollection AddNpcShopParticipant<TOwner>(this IServiceCollection services, int[] npcIds,
        int[] shopIds, Func<TOwner, NpcShopVisit, CancellationToken, ValueTask<bool>> admits,
        bool refusesStaleRequests = false) where TOwner : notnull =>
        services.AddSingleton<INpcShopParticipant>(sp =>
        {
            var owner = sp.GetRequiredService<TOwner>();
            return new DelegatedNpcShopParticipant(typeof(TOwner).Name, npcIds, shopIds,
                (visit, ct) => admits(owner, visit, ct), refusesStaleRequests);
        });

    private sealed class DelegatedNpcShopParticipant(string owner, int[] npcIds, int[] shopIds,
        Func<NpcShopVisit, CancellationToken, ValueTask<bool>> admits, bool refusesStaleRequests) : INpcShopParticipant
    {
        public IReadOnlyCollection<int> NpcIds => npcIds;
        public IReadOnlyCollection<int> ShopIds => shopIds;
        public bool RefusesStaleRequests => refusesStaleRequests;

        public ValueTask<bool> AdmitsAsync(NpcShopVisit visit, CancellationToken ct) => admits(visit, ct);

        public override string ToString() => owner;
    }
}
