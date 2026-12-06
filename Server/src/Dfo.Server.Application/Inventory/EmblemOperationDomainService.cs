using Dfo.Server.Abstractions.Achievements;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Inventory;

internal sealed class EmblemOperationDomainService(EmblemOperationRuleService rules,
    IBusinessInventorySlotDomainService slots, IItemLifecycleDomainService lifecycle,
    IItemDeliveryDomainService delivery, IEquipmentDomainService equipment,
    ICharacterItemUseDomainService itemUse, ITownAreaDomainService areas, IEventService events, TimeProvider clock)
    : IEmblemOperationDomainService
{
    private static readonly EmblemOperationResult Invalid = new(null);

    public async ValueTask<EmblemOperationResult> CompoundAsync(SelectedSessionIdentity session,
        IReadOnlyList<EmblemMaterial> inputs, IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        footprint.DemandActive(session);
        if (inputs.Count is < 2 or > 5
            || areas.Find(session.CharacterId) is not { SharesTownPresence: true } area || area.Session != session)
            return Invalid;

        var costs = new List<Cost>();
        var now = clock.GetUtcNow();
        int? grade = null;
        foreach (var group in inputs.GroupBy(input => input.Slot))
        {
            var expected = group.First();
            if (group.Key.Space != BusinessInventorySpace.AvatarEmblem
                || group.Any(input => input.ItemId != expected.ItemId)
                || await FindCostAsync(session, expected, group.Count(), now, ct).ConfigureAwait(false) is not { } cost
                || await rules.GradeAsync(cost.Item.ItemId, ct).ConfigureAwait(false) is not { } current)
                return Invalid;
            if (grade is { } first && first != current)
                return new(null, EmblemOperationRejection.DifferentGrades);
            grade = current;
            costs.Add(cost);
        }

        if (grade is null || await rules.DrawAsync(grade.Value, inputs.Count, ct).ConfigureAwait(false) is not { } reward)
            return Invalid;

        foreach (var cost in costs)
            await ConsumeAsync(cost, ct).ConfigureAwait(false);

        var granted = await DeliverAsync(session, reward.ItemId, reward.Count, ct).ConfigureAwait(false);
        var changes = granted.Inventory.Select(item => new EmblemSlotChange(item.Slot, item.Snapshot,
            costs.Any(cost => cost.Slot == item.Slot && cost.Count == cost.Item.Count))).ToList();
        foreach (var cost in costs)
            if (!changes.Any(change => change.Slot == cost.Slot))
                changes.Add(await RemainingAsync(cost, ct).ConfigureAwait(false));

        footprint.RecordInventorySlots(session, changes.Select(change => change.Slot).ToArray());
        return new(new(reward.ItemId, reward.Count, changes));
    }

    public async ValueTask<EmblemOperationResult> CollectAsync(SelectedSessionIdentity session,
        EmblemCollectionInput input, IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        footprint.DemandActive(session);
        if (input.Target.Space != BusinessInventorySpace.CarriedEquipment
            || input.Box.Slot.Space is not (BusinessInventorySpace.Material or BusinessInventorySpace.Consumable
                or BusinessInventorySpace.QuickSlot))
            return Invalid;

        var now = clock.GetUtcNow();
        if (await FindCostAsync(session, input.Box, 1, now, ct).ConfigureAwait(false) is not { } box
            || await equipment.Of(session.CharacterId).FindAtAsync(input.Target, ct).ConfigureAwait(false) is not { } instance
            || await instance.ReadAsync(ct).ConfigureAwait(false) is not { } target
            || target.ItemId != input.TargetItemId || !EmblemOperationRuleService.IsAvailable(target.Snapshot, now))
            return Invalid;
        if (await rules.RejectCollectionAsync(box.Item.ItemId, target.Snapshot, ct).ConfigureAwait(false) is { } rejection)
            return new(null, rejection);
        if (await itemUse.CanUseAtAsync(session.CharacterId, box.Item.ItemId, now, ct).ConfigureAwait(false) != ItemUsability.Allowed)
            return Invalid;

        var itemId = target.Snapshot.EmblemId1;
        var granted = await DeliverAsync(session, itemId, 1, ct).ConfigureAwait(false);
        var emptied = await instance.ClearEmblemsAsync(ct).ConfigureAwait(false);
        await ConsumeAsync(box, ct).ConfigureAwait(false);
        await events.EnqueueAsync(new ItemUsed(session.CharacterId, box.Item.ItemId, 1), ct).ConfigureAwait(false);

        var changes = granted.Inventory.Select(item => new EmblemSlotChange(item.Slot, item.Snapshot)).ToList();
        changes.Add(new(input.Target, emptied.Snapshot));
        changes.Add(await RemainingAsync(box, ct).ConfigureAwait(false));
        footprint.RecordInventorySlots(session, changes.Select(change => change.Slot).ToArray());
        return new(new(itemId, 1, changes));
    }

    private async ValueTask<Cost?> FindCostAsync(SelectedSessionIdentity session, EmblemMaterial material,
        int count, DateTimeOffset now, CancellationToken ct)
    {
        if (slots.Find(session.CharacterId, material.Slot) is not { } bound
            || await bound.Container.GetAsync(bound.Slot.Index, ct).ConfigureAwait(false) is not { IsPile: true } item
            || item.ItemId != material.ItemId || item.Count < count || !EmblemOperationRuleService.IsAvailable(item.Snapshot, now))
            return null;
        return new(material.Slot, bound.Container, item, count);
    }

    private ValueTask<ItemDeliveryReceipt> DeliverAsync(SelectedSessionIdentity session, int itemId, int count,
        CancellationToken ct) =>
        delivery.GrantToInventoryAsync(session.AccountId, session.CharacterId, [new(itemId, count)], "徽章",
            ct, mailOverflow: false, options: ItemDeliveryOptions.FullInventory);

    private async ValueTask ConsumeAsync(Cost cost, CancellationToken ct) =>
        await ItemContainerOperations.ConsumeAsync(cost.Container, cost.Item, cost.Count, lifecycle, ct).ConfigureAwait(false);

    private static async ValueTask<EmblemSlotChange> RemainingAsync(Cost cost, CancellationToken ct) =>
        new(cost.Slot, (await cost.Container.GetAsync(cost.Slot.Index, ct).ConfigureAwait(false))?.Snapshot);

    private sealed record Cost(BusinessSlot Slot, IBusinessItemContainer Container, ItemReference Item, int Count);
}
