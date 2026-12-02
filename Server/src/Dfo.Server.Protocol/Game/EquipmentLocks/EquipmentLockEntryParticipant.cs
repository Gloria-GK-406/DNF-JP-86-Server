using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.EquipmentLocks;

/// <summary>Completes the selected character's equipment unlocks that came due while it was away.</summary>
/// <remarks>Before the snapshot, so the inventory it reads carries the locks as they now stand.</remarks>
internal sealed class EquipmentLockEntryParticipant(IEquipmentLockDomainService equipmentLocks) : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.EquipmentLockCompletion;

    public ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken) =>
        equipmentLocks.CompleteAtEntryAsync(context.Character.Identity.CharacterId, cancellationToken);
}
