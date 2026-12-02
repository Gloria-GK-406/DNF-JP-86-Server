using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.Dungeons;

/// <summary>Applies what dungeons left behind for the selected character, before anything reads the character.</summary>
/// <remarks>
/// A recovered effect can change the character itself -- its level, its experience -- so the character every later
/// write and the snapshot read from is the one read again here. An incomplete recovery fails the entry.
/// </remarks>
internal sealed class DungeonEffectRecoveryEntryParticipant(IDungeonEffectEntryRecoveryDomainService recovery) : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.DungeonEffectRecovery;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        if (await recovery.RecoverAsync(context.Account, context.Character, cancellationToken).ConfigureAwait(false)
            is { } reloaded)
            context.ReplaceCharacter(reloaded);
    }
}
