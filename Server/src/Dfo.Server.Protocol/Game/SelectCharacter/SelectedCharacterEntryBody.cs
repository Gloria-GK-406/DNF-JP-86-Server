using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Dfo.Server.Protocol.Game.StateSynchronization;

namespace Dfo.Server.Protocol.Game.SelectCharacter;

/// <summary>The selected character's own entry frames at the body slots of <see cref="SessionEntrySlots"/>.</summary>
/// <remarks>
/// Each segment is projected from the entry snapshot as the slot finds it, so the premium service state reads the
/// snapshot after the quest synchronization and pet revival replaced it, while the trailing equipment lock reads it
/// before them. Both go out only when the frames after the completion marker are sent.
/// </remarks>
internal sealed class SelectedCharacterEntryBody : ISessionEntryBody
{
    public async ValueTask WriteAsync(SessionEntrySlot slot, SessionEntryState entry, ISessionEntryFrames frames,
        CancellationToken cancellationToken)
    {
        if (ReferenceEquals(slot, SessionEntrySlots.TrailingEquipmentLock))
        {
            if (!entry.SendsTrailingFrames) return;
            var snapshot = entry.Snapshot;
            await frames.RegisterExplicitAsync(new GameExplicitMessageDelivery(
                    [new TrailingEquipmentLockSnapshotMessage(snapshot.CharacterInventory, snapshot.AccountInventory)], []),
                cancellationToken).ConfigureAwait(false);
            return;
        }

        if (ReferenceEquals(slot, SessionEntrySlots.PremiumService))
        {
            if (!entry.SendsTrailingFrames) return;
            var snapshot = entry.Snapshot;
            await frames.RegisterExplicitAsync(new GameExplicitMessageDelivery(
                    [new PremiumServiceStateMessage(snapshot.Account.Entitlements,
                        snapshot.CharacterEntry.Progression.PremiumUsageSlots, snapshot.World.PreparedAt)], []),
                cancellationToken).ConfigureAwait(false);
            return;
        }

        throw new InvalidOperationException($"The selected character entry body has no segment for slot {slot.Name}.");
    }
}
