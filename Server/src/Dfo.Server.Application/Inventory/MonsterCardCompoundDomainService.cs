using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Inventory;

internal sealed class MonsterCardCompoundRuleService(IMonsterCardCompoundDefinitionSource content,
    IItemPlacementRuleService placements, ILotteryRandomSource random)
{
    private const int RateScale = 10_000;

    public async ValueTask<Preparation> DrawAsync(int binderId, int firstId, int secondId, CancellationToken ct)
    {
        // These are the two ordinary PVF families with the two-card description.
        if (binderId is not (2600479 or 2600480 or 2600481 or 2682573 or 2682574 or 2682575)
            || await content.GetBinderTypeAsync(binderId, ct).ConfigureAwait(false) is not { } bindType
            || bindType is < 0 or > 2
            || await content.GetMaterialRarityAsync(firstId, ct).ConfigureAwait(false) is not { } rarity
            || rarity is < 0 or > 3
            || await content.GetMaterialRarityAsync(secondId, ct).ConfigureAwait(false) is not (>= 0 and <= 3) and not null)
            return new(null, MonsterCardCompoundRejection.InvalidRequest);

        var secondRarity = firstId == secondId ? rarity : await content.GetMaterialRarityAsync(secondId, ct).ConfigureAwait(false);
        if (secondRarity is null or < 0 or > 3) return new(null, MonsterCardCompoundRejection.InvalidRequest);
        if (secondRarity != rarity) return new(null, MonsterCardCompoundRejection.DifferentRarity);

        if (await content.GetCompoundDefinitionAsync(ct).ConfigureAwait(false) is not { } definition
            || !definition.Rates.TryGetValue(bindType, out var rate)
            || rate.Upgrade is < 0 or > RateScale || rate.Special != 0
            || !definition.Pools.TryGetValue(rarity, out var pool))
            return new(null, MonsterCardCompoundRejection.InvalidRequest);

        // ImportExpertJobScript and get_bind_result in the 70 reference identify both dedicated binder rates.
        if (rarity < 3 && rate.Upgrade > 0)
        {
            if (!definition.Pools.TryGetValue(rarity + 1, out var upgraded))
                return new(null, MonsterCardCompoundRejection.InvalidRequest);
            if (random.NextInt64(RateScale) < rate.Upgrade) pool = upgraded;
        }

        var total = pool.Sum(candidate => (long)candidate.Weight);
        if (total <= 0) return new(null, MonsterCardCompoundRejection.InvalidRequest);
        var roll = random.NextInt64(total);
        foreach (var candidate in pool)
        {
            if (roll < candidate.Weight)
            {
                var placement = await placements.PlacementForAsync(candidate.ItemId, ct).ConfigureAwait(false);
                if (placement is not { WorldClass: ItemWorldClass.Interchangeable } || !IsCardSpace(placement.Destination.Space))
                    return new(null, MonsterCardCompoundRejection.InvalidRequest);
                // The result belongs in its card tab even when general item delivery can reach the quick bar.
                var grant = new ItemDeliveryGrant(candidate.ItemId, 1)
                    { PlacementConstraint = new(placement.Destination, placement.StackLimit) };
                return new(grant, MonsterCardCompoundRejection.None);
            }
            roll -= candidate.Weight;
        }
        throw new InvalidOperationException("Monster card compound draw exceeded its pool.");
    }

    internal static bool IsCardSpace(BusinessInventorySpace space) =>
        space is BusinessInventorySpace.Material or BusinessInventorySpace.ExpertMaterial;

    internal readonly record struct Preparation(ItemDeliveryGrant? Grant, MonsterCardCompoundRejection Rejection);
}

internal sealed class MonsterCardCompoundDomainService(MonsterCardCompoundRuleService rules,
    ITownAreaDomainService towns, ICharacterItemUseDomainService itemUse, IBusinessInventorySlotDomainService slots,
    IItemLifecycleDomainService lifecycle, IItemDeliveryDomainService delivery, TimeProvider clock)
    : IMonsterCardCompoundDomainService
{
    public async ValueTask<MonsterCardCompoundResult> CompoundAsync(SelectedSessionIdentity session, MonsterCardCompoundInput input,
        IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        footprint.DemandEffects(new(session.AccountId, session.CharacterId, session));
        if (towns.Find(session.CharacterId)?.Session != session
            || input.Binder.Space is not (BusinessInventorySpace.Consumable or BusinessInventorySpace.QuickSlot)
            || !MonsterCardCompoundRuleService.IsCardSpace(input.First.Space)
            || !MonsterCardCompoundRuleService.IsCardSpace(input.Second.Space))
            return new(null, MonsterCardCompoundRejection.InvalidRequest);

        var now = clock.GetUtcNow();
        var sameMaterialSlot = input.First == input.Second;
        var binder = await ReadCostAsync(input.Binder, 1).ConfigureAwait(false);
        var first = await ReadCostAsync(input.First, sameMaterialSlot ? 2 : 1).ConfigureAwait(false);
        var second = sameMaterialSlot ? first : await ReadCostAsync(input.Second, 1).ConfigureAwait(false);
        if (binder is null || first is null || second is null
            || await itemUse.CanUseAtAsync(session.CharacterId, binder.Item.ItemId, now, ct).ConfigureAwait(false) != ItemUsability.Allowed)
            return new(null, MonsterCardCompoundRejection.InvalidRequest);

        var plan = await rules.DrawAsync(binder.Item.ItemId, first.Item.ItemId, second.Item.ItemId, ct).ConfigureAwait(false);
        if (plan.Grant is not { } product) return new(null, plan.Rejection);

        Cost[] costs = sameMaterialSlot ? [binder, first] : [binder, first, second];
        foreach (var cost in costs)
            await ItemContainerOperations.ConsumeAsync(cost.Bound.Container, cost.Item, cost.Count, lifecycle, ct).ConfigureAwait(false);

        var reward = await delivery.GrantToInventoryAsync(session.AccountId, session.CharacterId, [product], "怪物卡片合成",
            ct, mailOverflow: false, options: ItemDeliveryOptions.FullInventory).ConfigureAwait(false);
        var output = reward.Inventory.Single();

        var changes = new List<InventorySlotEffectChange>(4) { new(output.Slot, output.Snapshot) };
        foreach (var cost in costs)
        {
            if (cost.Bound.Slot == output.Slot) continue;
            var remaining = await cost.Bound.Container.GetAsync(cost.Bound.Slot.Index, ct).ConfigureAwait(false);
            changes.Add(new(cost.Bound.Slot, remaining?.Snapshot));
        }
        footprint.RecordInventorySlots(session, changes.Select(change => change.Slot).ToArray());
        return new(new(output.Slot, product.ItemId, changes, now));

        async ValueTask<Cost?> ReadCostAsync(BusinessSlot slot, int count)
        {
            if (slots.Find(session.CharacterId, slot) is not { } bound
                || await bound.Container.GetAsync(slot.Index, ct).ConfigureAwait(false) is not { IsPile: true } item
                || item.Count < count || item.Snapshot.IsMirror || item.Snapshot.EquipmentLockId != 0
                || item.Snapshot.SortLockFlag != 0 || item.Snapshot.Lifetime.IsExpired(now))
                return null;
            return new(bound, item, count);
        }
    }

    private sealed record Cost(BoundInventorySlot Bound, ItemReference Item, int Count);
}
