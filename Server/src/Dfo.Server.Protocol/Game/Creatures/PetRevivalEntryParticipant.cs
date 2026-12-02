using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Dfo.Server.Protocol.Game.StateSynchronization;

namespace Dfo.Server.Protocol.Game.Creatures;

/// <summary>Revives the selected character's pet when it needs it and shows the client the revival.</summary>
/// <remarks>
/// A revival replaces the entry snapshot for everything after it, frames or not; its frame goes out only when the
/// frames after the completion marker are sent.
/// </remarks>
internal sealed class PetRevivalEntryParticipant(ISelectCharacterPetEntryDomainService pets) : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.Pet;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        if (await pets.ReviveAsync(context.Session, context.Snapshot, cancellationToken).ConfigureAwait(false) is not { } revival)
            return;
        context.Replace(revival.Result);
        if (context.SendsTrailingFrames)
            await context.Frames.RegisterExplicitAsync(
                new GameExplicitMessageDelivery([new PetRevivalStateMessage(revival.State)], []),
                cancellationToken).ConfigureAwait(false);
    }
}
