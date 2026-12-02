using Dfo.Server.Abstractions.Achievements;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.Achievements;

/// <summary>Prepares the selected character's achievements for its level and unlocks those it now satisfies.</summary>
/// <remarks>The level is the character's as the dungeon effects recovered before this slot left it.</remarks>
internal sealed class AchievementEntryParticipant(IAchievementDomainService achievements) : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.AchievementPreparation;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        var character = context.Character;
        await achievements.PrepareAsync(character.Identity.CharacterId, character.Progression.Level, cancellationToken)
            .ConfigureAwait(false);
        _ = await achievements.UnlockSatisfiedAchievementsAsync(character.Identity.CharacterId, cancellationToken)
            .ConfigureAwait(false);
    }
}
