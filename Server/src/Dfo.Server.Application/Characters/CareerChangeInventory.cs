using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Characters;

internal sealed class CareerChangeInventory(IBusinessInventorySlotDomainService slots, ICharacterContainerDomainService containers,
    IMaterialConsumptionDomainService consumption, CareerChangeRuleService rules)
{
    private static readonly BusinessSlot SecondaryWeaponSlot = new(BusinessInventorySpace.WornEquipment, 12);

    public async ValueTask<bool> HasCareerEquipmentAsync(CharacterId character, CharacterCareer career, CancellationToken ct)
    {
        if (career.Job == 12 && containers.FindContainer(character, InventoryContainerType.KnightShieldEquipped) is { } shields
            && (await shields.GetAllAsync(ct).ConfigureAwait(false)).Count > 0)
            return true;
        var bound = slots.Find(character, SecondaryWeaponSlot);
        var secondary = bound is null ? null : await bound.Container.GetAsync(bound.Slot.Index, ct).ConfigureAwait(false);
        return secondary is not null && (career.Job == 12
            || await rules.IsSupportWeaponAsync(career, secondary, SecondaryWeaponSlot, ct).ConfigureAwait(false));
    }

    public async ValueTask<CareerChangeResult> PayBookAsync(SelectedSessionIdentity session, BusinessSlot source,
        CharacterCareer before, int level, DateTimeOffset at, CancellationToken ct)
    {
        if (source.Space is not (BusinessInventorySpace.Consumable or BusinessInventorySpace.Material
            or BusinessInventorySpace.QuickSlot))
            return new(CareerChangeStatus.SourceMissing);
        var bound = slots.Find(session.CharacterId, source);
        var book = bound is null ? null : await bound.Container.GetAsync(source.Index, ct).ConfigureAwait(false);
        if (book is null || book.Count <= 0) return new(CareerChangeStatus.SourceMissing);
        var decision = await rules.BookAsync(book, before, level, at, ct).ConfigureAwait(false);
        if (decision.Refusal is { } refusal) return new(refusal);

        var material = decision.Material ?? throw new InvalidOperationException("Career change material is missing.");
        var bag = containers.FindContainer(session.CharacterId, InventoryContainerType.Main);
        if (bag is null) return new(CareerChangeStatus.SourceMissing);
        var costs = new List<MaterialCost> { new(source, book.ItemId, 1) };
        var remaining = material.Count;
        foreach (var item in await bag.GetAllAsync(ct).ConfigureAwait(false))
        {
            if (item.ItemId != material.ItemId || !item.IsPile || item.Count <= 0
                || item.Snapshot.EquipmentLockId != 0 || item.Snapshot.Lifetime.IsExpired(at))
                continue;
            var materialSlot = slots.FromStorage(new(bag, item.StorageSlotIndex)).Slot;
            if (materialSlot == source || !materialSlot.Space.IsCarriedItemSpace()) continue;
            var quantity = Math.Min(remaining, item.Count);
            costs.Add(new(materialSlot, material.ItemId, quantity));
            remaining -= quantity;
            if (remaining == 0) break;
        }
        if (remaining > 0) return new(CareerChangeStatus.InsufficientMaterials);

        var payment = await consumption.ConsumeAsync(session, costs, ct).ConfigureAwait(false);
        return payment.Success ? new(CareerChangeStatus.Changed, Debits: payment.Debits)
            : new(CareerChangeStatus.InvalidBook);
    }
}
