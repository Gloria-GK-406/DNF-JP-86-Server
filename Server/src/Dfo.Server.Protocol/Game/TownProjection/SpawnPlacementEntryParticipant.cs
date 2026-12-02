using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.TownProjection;

/// <summary>Puts the selected character at its channel's spawn, storing it where the channel keeps positions.</summary>
/// <remarks>Right after the snapshot: every frame and every later slot reads the character where it enters.</remarks>
internal sealed class SpawnPlacementEntryParticipant(ISelectCharacterSpawnDomainService spawns) : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.SpawnPlacement;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken) =>
        context.Replace(await spawns.PlaceAtSpawnAsync(context.Session, context.Snapshot, cancellationToken).ConfigureAwait(false));
}
