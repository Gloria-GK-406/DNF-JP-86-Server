using System.Collections.Immutable;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Inventory;

internal sealed class EquipmentDomainService(ICharacterBusinessInventoryDomainService inventories,
    IDomainTransactionAccessor transactions) : IEquipmentDomainService
{
    public IEquipmentCollection Of(CharacterId owner)
    {
        if (owner.Value <= 0) throw new ArgumentOutOfRangeException(nameof(owner));
        var transaction = transactions.Current
            ?? throw new InvalidOperationException("Equipment instances require an open domain transaction.");
        return new EquipmentCollection(owner, inventories, transactions, transaction);
    }
}

internal sealed class EquipmentCollection(CharacterId owner, ICharacterBusinessInventoryDomainService inventories,
    IDomainTransactionAccessor transactions, IDomainTransaction transaction) : IEquipmentCollection
{
    private void EnsureActive()
    {
        if (!ReferenceEquals(transactions.Current, transaction))
            throw new InvalidOperationException("Obtain a new equipment collection for the current transaction.");
    }
    public async ValueTask<IEquipmentInstance?> FindAsync(int uid, CancellationToken ct)
    {
        EnsureActive();
        if (uid <= 0) return null;
        foreach (var space in Enum.GetValues<BusinessInventorySpace>())
        {
            if (space is BusinessInventorySpace.AccountCargo or BusinessInventorySpace.SharedMaterial
                || ItemContainerAdmission.For(space).Allowed == ItemTraits.None) continue;
            var container = inventories.GetStore(owner, BusinessInventoryOwnership.StoreOf(space)).FindContainer(space);
            if (container is null) continue;
            foreach (var item in await container.GetAllAsync(ct).ConfigureAwait(false))
                if (!item.IsPile && item.Type.HasFlag(ItemTraits.Equipment) && item.ItemUid?.Value == uid)
                    return await container.GetEquipmentAsync(item.SlotIndex, ct).ConfigureAwait(false);
        }
        return null;
    }
    public ValueTask<IEquipmentInstance?> FindAtAsync(BusinessSlot slot, CancellationToken ct)
    {
        EnsureActive();
        if (slot.Space is BusinessInventorySpace.AccountCargo or BusinessInventorySpace.SharedMaterial
            || ItemContainerAdmission.For(slot.Space).Allowed == ItemTraits.None)
            return ValueTask.FromResult<IEquipmentInstance?>(null);
        var container = inventories.GetStore(owner, BusinessInventoryOwnership.StoreOf(slot.Space)).FindContainer(slot.Space);
        return container is null ? ValueTask.FromResult<IEquipmentInstance?>(null) : container.GetEquipmentAsync(slot.Index, ct);
    }
}

internal sealed class EquipmentInstance(IBusinessItemContainer container, ItemReference reference,
    IItemLifecycleDomainService lifecycle) : IEquipmentInstance
{
    public ItemReference Reference => reference;
    public int ItemUid => reference.ItemUid!.Value.Value;
    public async ValueTask<ItemReference> ReadAsync(CancellationToken ct)
    {
        var current = await container.GetAsync(reference.SlotIndex, ct).ConfigureAwait(false);
        if (current is null || !reference.SameOccupancyAs(current)
            || current.IsPile || !current.Type.HasFlag(ItemTraits.Equipment))
            throw new InvalidOperationException("Equipment reference no longer occupies its original slot.");
        return current;
    }
    public ValueTask<ItemReference> OpenSocketsAsync(ImmutableArray<ushort> types, CancellationToken ct) =>
        ChangeAsync(core =>
        {
            if (types.Length is < 1 or > 2 || core.EmblemSocketCount != 0)
                throw new InvalidOperationException("Equipment sockets cannot be reopened.");
            return core with { EmblemSocketCount = (byte)types.Length, EmblemId1 = -1, EmblemId2 = types.Length == 2 ? -1 : 0 };
        }, ct);

    public ValueTask<ItemReference> EmbedAsync(ImmutableArray<ushort> types, ImmutableArray<SocketEmbedding> emblems, CancellationToken ct) =>
        ChangeAsync(core =>
        {
            if (types.Length is < 1 or > 2 || core.EmblemSocketCount != types.Length
                || emblems.IsDefaultOrEmpty || emblems.Any(x => x.SocketIndex >= types.Length || x.ItemId <= 0)
                || emblems.Select(x => x.SocketIndex).Distinct().Count() != emblems.Length)
                throw new InvalidOperationException("Invalid equipment socket mutation.");
            var changed = core;
            foreach (var emblem in emblems) changed = emblem.SocketIndex == 0
                ? changed with { EmblemId1 = emblem.ItemId } : changed with { EmblemId2 = emblem.ItemId };
            return changed;
        }, ct);

    public ValueTask<ItemReference> SetReinforcementLevelAsync(byte level, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(level, (byte)31);
        return ChangeAsync(core => core with { Attribute = (byte)((core.Attribute & 0xE0) | level) }, ct);
    }

    public ValueTask<ItemReference> ClearEmblemsAsync(CancellationToken ct) =>
        ChangeAsync(core =>
        {
            if (core.EmblemSocketCount is < 1 or > 2)
                throw new InvalidOperationException("Equipment has no supported emblem sockets to empty.");
            return core with { EmblemId1 = -1, EmblemId2 = core.EmblemSocketCount == 2 ? -1 : 0 };
        }, ct);

    public ValueTask<ItemReference> SetEnchantmentAsync(int cardId, byte? upgradeCount, CancellationToken ct)
    {
        if (cardId < 0) throw new ArgumentOutOfRangeException(nameof(cardId));
        return ChangeAsync(core => core with
        {
            EnchantCardId = cardId,
            EnchantUpgradeCount = upgradeCount ?? core.EnchantUpgradeCount
        }, ct);
    }

    public ValueTask<ItemReference> ResealAsync(byte nextCount, CancellationToken ct) =>
        ChangeAsync(core =>
        {
            if (core.SealFlag != 0 || nextCount is < 1 or > 7 || nextCount != core.ResealCount + 1)
                throw new InvalidOperationException("Invalid equipment reseal transition.");
            return core with { SealFlag = 1, Attribute = (byte)((core.Attribute & 0x1F) | (nextCount << 5)) };
        }, ct);

    public ValueTask<ItemReference> SetForgingLevelAsync(byte level, CancellationToken ct) =>
        ChangeAsync(core => core with { GenuineUpgrade = level }, ct);

    public ValueTask<ItemReference> SetDimensionalAttributeAsync(byte type, ushort value, CancellationToken ct) =>
        ChangeAsync(core => core with { AmplifyType = type, AmplifyValue = value }, ct);

    public ValueTask<ItemReference> SetMagicSealOptionsAsync(IReadOnlyList<RandomOptionState> options,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.Count is < 1 or > 3 || options.Any(option => option is null))
            throw new ArgumentException("An equipment piece has one to three magic-seal options.", nameof(options));
        var copy = options.ToArray();
        return ChangeAsync(core => core with
        {
            RandomOption0 = copy[0],
            RandomOption1 = copy.Length > 1 ? copy[1] : new(0, 0, 0),
            RandomOption2 = copy.Length > 2 ? copy[2] : new(0, 0, 0),
            RandomOptionState = 0,
            RandomOptionChangedIndex = byte.MaxValue,
            RandomOptionChangeState = 0,
            RandomOptionChange = new(0, 0, 0),
        }, ct);
    }

    public ValueTask<ItemReference> SetDurabilityAsync(ushort value, CancellationToken ct) =>
        ChangeAsync(core => core with { Durability = value }, ct);

    public async ValueTask<ItemReference> DecreaseDurabilityAsync(ushort amount, CancellationToken ct)
    {
        if (amount == 0) throw new ArgumentOutOfRangeException(nameof(amount));
        var current = await ReadAsync(ct).ConfigureAwait(false);
        if (current.Snapshot.Durability == 0) return current;
        return await container.UpdateAsync(reference,
            core => core with { Durability = (ushort)Math.Max(0, core.Durability - amount) }, ct).ConfigureAwait(false);
    }

    public ValueTask<ItemReference> SetGrowthAsync(ushort experience, byte maintainedFatigue, CancellationToken ct) =>
        ChangeAsync(core => core with { GrowthExperience = experience, GrowthMaintainedFatigue = maintainedFatigue }, ct);

    public ValueTask<ItemReference> TransformAsync(int templateId, Func<ItemSnapshot, ItemSnapshot> retain, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(templateId);
        ArgumentNullException.ThrowIfNull(retain);
        return ChangeAsync(core =>
        {
            if (core.ItemId == templateId) throw new InvalidOperationException("A transformation must change the template.");
            var next = retain(core with { ItemId = templateId });
            if (next.ItemId != templateId || next.ItemUid != core.ItemUid)
                throw new InvalidOperationException("A transformation keeps the piece's identity and the requested template.");
            return next;
        }, ct);
    }

    public async ValueTask<ItemReference> DestroyAsync(CancellationToken ct)
    {
        var before = await ReadAsync(ct).ConfigureAwait(false);
        await lifecycle.DeleteItemAsync(await container.TakeAsync(reference, null, ct).ConfigureAwait(false), ct).ConfigureAwait(false);
        return before;
    }
    private async ValueTask<ItemReference> ChangeAsync(Func<ItemSnapshot, ItemSnapshot> change, CancellationToken ct)
    {
        _ = await ReadAsync(ct).ConfigureAwait(false);
        return await container.UpdateAsync(reference, change, ct).ConfigureAwait(false);
    }
}
