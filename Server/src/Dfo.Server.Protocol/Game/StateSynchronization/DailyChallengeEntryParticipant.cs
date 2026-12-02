using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.StateSynchronization;

/// <summary>Prepares the selected character's daily challenges for its level and the current business day.</summary>
internal sealed class DailyChallengeEntryParticipant(IDailyChallengeDomainService dailyChallenges, TimeProvider clock)
    : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.DailyChallengePreparation;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        var character = context.Character;
        _ = await dailyChallenges.PrepareAsync(character.Identity.CharacterId, character.Progression.Level,
            clock.GetUtcNow(), cancellationToken).ConfigureAwait(false);
    }
}
