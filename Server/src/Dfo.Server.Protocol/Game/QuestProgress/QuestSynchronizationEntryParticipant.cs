using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Dfo.Server.Protocol.Game.StateSynchronization;

namespace Dfo.Server.Protocol.Game.QuestProgress;

/// <summary>Synchronizes the selected character's accepted quests and shows the client their progress.</summary>
/// <remarks>
/// A change replaces the entry snapshot for everything after it, frames or not; its progress frame goes out only
/// when the frames after the completion marker are sent.
/// </remarks>
internal sealed class QuestSynchronizationEntryParticipant(ISelectCharacterQuestEntryDomainService quests) : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.Quests;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        if (await quests.SynchronizeAsync(context.Session, context.Snapshot, cancellationToken).ConfigureAwait(false)
            is not { } change)
            return;
        context.Replace(change.Result);
        if (context.SendsTrailingFrames)
            await context.Frames.RegisterExplicitAsync(
                new GameExplicitMessageDelivery([new AcceptedQuestProgressMessage(change.State.Quests)], []),
                cancellationToken).ConfigureAwait(false);
    }
}
