using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.LearnSkill;

/// <summary>Brings the selected character's skills back within what its expired expert contracts allow.</summary>
/// <remarks>Before the snapshot, which reads the skills as this left them.</remarks>
internal sealed class ExpertSkillEntryParticipant(IExpertSkillEntryReconciliationDomainService expertSkills) : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.ExpertSkillReconciliation;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken) =>
        _ = await expertSkills.ReconcileAsync(context.Account, context.Character, cancellationToken).ConfigureAwait(false);
}
