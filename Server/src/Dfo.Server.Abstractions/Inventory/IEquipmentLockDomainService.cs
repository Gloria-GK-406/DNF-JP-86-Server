using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Abstractions.Inventory;

public enum EquipmentLockAction { Lock, RequestUnlock, CancelUnlock }

public enum EquipmentLockRefusal { None, InvalidState, EmptySlot, NoLockId }

public sealed record EquipmentLockResult(EquipmentLockRefusal Refusal, int RemainingSeconds = 0);

/// <param name="Item">The equipment the deadline was read for; completion requires that same item in the slot.</param>
public sealed record DueEquipmentUnlock(CharacterId Character, ContainerId Container, int Slot,
    ItemIdentity? Item, DateTimeOffset UnlockAt);

public readonly record struct EquipmentUnlockResult(bool Completed, BusinessSlot? VisibleSlot);

public interface IEquipmentLockDomainService
{
    ValueTask<EquipmentLockResult> ChangeAsync(CharacterId character, BusinessSlot slot,
        EquipmentLockAction action, CancellationToken ct);

    ValueTask<IReadOnlyList<DueEquipmentUnlock>> FindDueAsync(CancellationToken ct);

    ValueTask<EquipmentUnlockResult> CompleteAsync(DueEquipmentUnlock due, CancellationToken ct);

    ValueTask CompleteAtEntryAsync(CharacterId character, CancellationToken ct);
}
