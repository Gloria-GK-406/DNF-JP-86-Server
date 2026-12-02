using Dfo.Server.Data.Game;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.NpcFavor;

/// <summary>The selected character's NPC favour, right after town readiness in the entry batch.</summary>
/// <remarks>The successful SELECT_CHARACTER response clears the previous character's favor cache.</remarks>
internal sealed class NpcFavorEntryParticipant : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.BatchAfterTownReady;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        foreach (var message in Frames(context.Snapshot))
            await context.Frames.RegisterAsync(message, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>What this slot adds to the batch: the favour, for a character that has any.</summary>
    internal static IReadOnlyList<IGameServerMessage> Frames(SelectCharacterResult snapshot) =>
        snapshot.NpcFavor.Count > 0 ? [new NpcFavorPointInfo(snapshot.NpcFavor)] : [];
}
