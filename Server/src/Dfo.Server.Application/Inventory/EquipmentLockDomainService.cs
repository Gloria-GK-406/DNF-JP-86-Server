using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Inventory;

internal sealed class EquipmentLockDomainService(
    ICharacterBusinessInventoryDomainService inventories,
    ICharacterContainerDomainService containers,
    ICharacterItemTable items,
    IEquipmentUnlockDeadlineTable deadlines,
    IItemDomainStore itemStore,
    IDomainTransactionAccessor transactions,
    EquipmentLockRuleService rules,
    TimeProvider clock) : IEquipmentLockDomainService
{
    private static readonly EquipmentLockResult Invalid = new(EquipmentLockRefusal.InvalidState);

    public async ValueTask<EquipmentLockResult> ChangeAsync(CharacterId character, BusinessSlot slot,
        EquipmentLockAction action, CancellationToken ct)
    {
        if (!IsEquipmentSpace(slot.Space)) return Invalid;
        var container = inventories.GetStore(character, BusinessInventoryOwnership.StoreOf(slot.Space))
            .FindContainer(slot.Space);
        if (container is not { IsPersistent: true } ||
            !container.StorageId.TryGetCharacterOwner(out var owner, out _) || owner != character ||
            slot.Index < 0 || slot.Index >= await container.OpenSlotCountAsync(ct).ConfigureAwait(false))
            return Invalid;

        var item = await container.GetAsync(slot.Index, ct).ConfigureAwait(false);
        if (item is null) return new(EquipmentLockRefusal.EmptySlot);
        var now = clock.GetUtcNow();
        var snapshot = item.Snapshot;
        if (!IsRealEquipment(snapshot) || snapshot.Lifetime.IsExpired(now))
            return Invalid;

        switch (action)
        {
            case EquipmentLockAction.Lock when snapshot.EquipmentLockId == 0:
                var lockId = await AllocateIdAsync(character, ct).ConfigureAwait(false);
                if (lockId == 0) return new(EquipmentLockRefusal.NoLockId);
                await container.UpdateAsync(item, value => value with { EquipmentLockId = lockId }, ct)
                    .ConfigureAwait(false);
                return new(EquipmentLockRefusal.None);

            case EquipmentLockAction.RequestUnlock when snapshot.EquipmentLockId != 0:
                if (snapshot.EquipmentUnlockAt is { } existing)
                    return new(EquipmentLockRefusal.None, RemainingSeconds(existing, now));
                var delay = rules.UnlockDelay;
                var unlockAt = now + delay;
                await container.UpdateAsync(item, value => value with { EquipmentUnlockAt = unlockAt }, ct)
                    .ConfigureAwait(false);
                return new(EquipmentLockRefusal.None, (int)delay.TotalSeconds);

            case EquipmentLockAction.CancelUnlock when snapshot.EquipmentUnlockAt > now:
                await container.UpdateAsync(item, value => value with { EquipmentUnlockAt = null }, ct)
                    .ConfigureAwait(false);
                return new(EquipmentLockRefusal.None);

            default:
                return Invalid;
        }
    }

    public ValueTask<IReadOnlyList<DueEquipmentUnlock>> FindDueAsync(CancellationToken ct) =>
        deadlines.ReadDueAsync(clock.GetUtcNow(), null, 128, ct);

    public async ValueTask CompleteAtEntryAsync(CharacterId character, CancellationToken ct)
    {
        var due = await deadlines.ReadDueAsync(clock.GetUtcNow(), character, int.MaxValue, ct).ConfigureAwait(false);
        foreach (var entry in due)
            await CompleteAsync(entry, ct).ConfigureAwait(false);
    }

    public async ValueTask<EquipmentUnlockResult> CompleteAsync(DueEquipmentUnlock due, CancellationToken ct)
    {
        var transaction = transactions.Current
            ?? throw new InvalidOperationException("Equipment unlock completion requires a transaction.");
        var session = itemStore.SessionIn(transaction);
        var item = await session.GetAsync(due.Container, due.Slot, ct).ConfigureAwait(false);
        if (due.Item is null || item is null || item.ItemUid != due.Item
            || item.Snapshot.EquipmentUnlockAt != due.UnlockAt
            || due.UnlockAt > clock.GetUtcNow())
            return default;

        await session.UpdateAsync(item, value => value with { EquipmentLockId = 0, EquipmentUnlockAt = null }, ct)
            .ConfigureAwait(false);
        if (!due.Container.TryGetCharacterOwner(out _, out var list)
            || containers.FindContainer(due.Character, list)?.Id != due.Container)
            return new(true, null);

        try { return new(true, A21InventoryLayout.ToBusinessSlot(new(list, due.Slot))); }
        catch (InventorySlotMappingException) { return new(true, null); }
    }

    internal static int RemainingSeconds(DateTimeOffset deadline, DateTimeOffset now) =>
        (int)Math.Clamp(Math.Ceiling((deadline - now).TotalSeconds), 0, int.MaxValue);

    private async ValueTask<byte> AllocateIdAsync(CharacterId character, CancellationToken ct)
    {
        var held = await items.ReadByCharacterAsync(character, ct).ConfigureAwait(false);
        var used = held.Select(item => item.Core.EquipmentLockId).ToHashSet();
        for (var id = 1; id <= byte.MaxValue; id++)
            if (!used.Contains((byte)id)) return (byte)id;
        return 0;
    }

    internal static bool IsProjectedLock(ItemReference item) =>
        item.Snapshot.EquipmentLockId != 0 && IsRealEquipment(item.Snapshot)
        && (item.ContainerId.TryGetCharacterOwner(out _, out var list)
            && (list != InventoryContainerType.Main || item.SlotIndex >= 3));

    private static bool IsRealEquipment(ItemSnapshot snapshot) =>
        !snapshot.IsPile && !snapshot.IsMirror
        && (snapshot.Type & (ItemTraits.Equipment | ItemTraits.Avatar | ItemTraits.Creature)) != 0;

    private static bool IsEquipmentSpace(BusinessInventorySpace space) => space is
        BusinessInventorySpace.CarriedEquipment or BusinessInventorySpace.PersonalCargo
        or BusinessInventorySpace.Avatar or BusinessInventorySpace.WornAvatar
        or BusinessInventorySpace.WornEquipment or BusinessInventorySpace.WornEquipmentExtension
        or BusinessInventorySpace.CreatureInventory or BusinessInventorySpace.CreatureEquipment
        or BusinessInventorySpace.WornCreature or BusinessInventorySpace.WornCreatureEquipment
        or BusinessInventorySpace.GuildMedal;
}
