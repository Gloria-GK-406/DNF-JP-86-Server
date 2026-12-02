using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.EntryInventory;

/// <summary>Tops the selected character up with what its daily refills owe it, and shows it the bag change.</summary>
/// <remarks>
/// The refill runs, and its delta goes out, BEFORE the post-marker frames. The reference
/// session puts its one UPDATE_ITEM_LIST immediately after USER_POSITION -- the batch's own
/// last frame -- and only then sends the invisibility flags, the clone title, the roster
/// payload and the honour level. Running the command after them put our delta four frames
/// too late. The batch before it is composed from the snapshot as it was before the refill; the
/// supplement after it from the refilled one.
/// </remarks>
internal sealed class DailyRefillEntryParticipant(ISelectCharacterEntryInventoryDomainService inventory) : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.DailyRefill;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        var refill = await inventory.ApplyDailyRefillAsync(context.Session, context.Snapshot, cancellationToken)
            .ConfigureAwait(false);
        context.Replace(refill.Result);
        if (context.SendsTrailingFrames && refill.CommittedUpdates.Count > 0)
            await context.Frames.RegisterExplicitAsync(
                new GameExplicitMessageDelivery(GameInventoryDelivery.Notifications(refill.CommittedUpdates), []),
                cancellationToken).ConfigureAwait(false);
    }
}
