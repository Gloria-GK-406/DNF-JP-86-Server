using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.EntryInventory;

/// <summary>Binds the selected character's containers, from scratch, to the items its snapshot read.</summary>
/// <remarks>
/// The binding is held in memory and does not roll back with the stage; a selection that fails afterwards leaves it to
/// the disconnect's departure, and the next entry binds again from scratch.
/// </remarks>
internal sealed class ContainerLeaseEntryParticipant(ISelectCharacterEntryInventoryDomainService inventory) : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.ContainerLease;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken) =>
        context.Replace(await inventory.PrepareLeaseAsync(context.Session, context.Snapshot, cancellationToken).ConfigureAwait(false));
}
