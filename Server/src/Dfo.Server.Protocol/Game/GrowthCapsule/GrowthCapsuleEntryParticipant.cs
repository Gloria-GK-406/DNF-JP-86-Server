using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Protocol.Game.MonsterDeath;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.GrowthCapsule;

/// <summary>Shows the selected character its experience with the growth capsule gauge, when it has one.</summary>
/// <remarks>
/// Only when the frames after the completion marker are sent and the snapshot carries the skill protocol mirror;
/// the gauge is read only then, outside any transaction, as a read needs none.
/// </remarks>
internal sealed class GrowthCapsuleEntryParticipant(IExperienceCapsuleDomainService growthCapsules) : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.GrowthCapsule;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        if (!context.SendsTrailingFrames) return;
        var snapshot = context.Snapshot;
        if (snapshot.CharacterEntry.Skills.ProtocolMirror is { } points
            && await growthCapsules.ReadAsync(context.Session.AccountId, snapshot.Character.Progression.Level,
                cancellationToken).ConfigureAwait(false) is { } gauge)
        {
            await context.Frames.RegisterAsync(
                new ExperienceNotification(snapshot.Character.Progression.Level, snapshot.Character.Progression.Experience,
                    points, snapshot.CharacterEntry.Public.Honor, ExperienceBonusLines.None,
                    GrowthCapsuleExperience: gauge),
                cancellationToken).ConfigureAwait(false);
        }
    }
}
