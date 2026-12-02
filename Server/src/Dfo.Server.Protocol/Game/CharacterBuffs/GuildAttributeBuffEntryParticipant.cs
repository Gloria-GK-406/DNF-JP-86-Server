using Dfo.Server.Data.Game;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.CharacterBuffs;

/// <summary>The buffs the selected character's guild attributes give it, last in the entry batch.</summary>
internal sealed class GuildAttributeBuffEntryParticipant : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.BatchTail;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        foreach (var message in Frames(context.Snapshot))
            await context.Frames.RegisterAsync(message, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>What this slot adds to the batch: one buff per guild attribute.</summary>
    internal static IReadOnlyList<IGameServerMessage> Frames(SelectCharacterResult snapshot) =>
        [.. snapshot.CharacterEntry.Public.GuildAttributes.Select(attributes => new CharacterBuffAdded(attributes.BuffId, State1: 1))];
}
