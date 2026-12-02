using Dfo.Server.Data.Game;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.GuildMemberInfo;

/// <summary>The selected character's guild rank, right after the user state in the entry batch.</summary>
/// <remarks>The client can apply its private guild rank after the selected actor exists.</remarks>
internal sealed class GuildMemberInfoEntryParticipant : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.BatchAfterUserState;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        foreach (var message in Frames(context.Snapshot))
            await context.Frames.RegisterAsync(message, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>What this slot adds to the batch for <paramref name="snapshot"/>: every character gets its rank.</summary>
    internal static IReadOnlyList<IGameServerMessage> Frames(SelectCharacterResult snapshot) =>
        [GuildMemberInfoMessage.From(snapshot.CharacterEntry.GuildMember)];
}
