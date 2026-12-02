using Dfo.Server.Data.Game;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.CareerChange;

/// <summary>The selected character's job management information, behind its guild rank in the entry batch.</summary>
internal sealed class CareerChangeEntryParticipant : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.BatchAfterGuildMember;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        foreach (var message in Frames(context.Snapshot))
            await context.Frames.RegisterAsync(message, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>What this slot adds to the batch: the job management state, for a character that has one.</summary>
    internal static IReadOnlyList<IGameServerMessage> Frames(SelectCharacterResult snapshot) =>
        snapshot.Character.CareerChange is { } careerChange ? [new CharacterManageInfoMessage(careerChange)] : [];
}
