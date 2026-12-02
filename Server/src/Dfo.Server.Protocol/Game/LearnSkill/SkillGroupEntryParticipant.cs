using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.LearnSkill;

/// <summary>Seeds the skill pages of the skill group the channel enters the selected character with, the first time.</summary>
/// <remarks>Only a group other than PvE has pages of its own; the snapshot reads them from the same resolution.</remarks>
internal sealed class SkillGroupEntryParticipant(ICharacterSkillGroupEntryDomainService skillGroups) : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.SkillGroupInitialization;

    public ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken) =>
        skillGroups.InitializeAsync(context.Account, context.Character, context.Channel, cancellationToken);
}
