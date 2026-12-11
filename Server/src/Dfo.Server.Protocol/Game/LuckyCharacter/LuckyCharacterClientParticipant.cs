using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.StateSynchronization;

namespace Dfo.Server.Protocol.Game.LuckyCharacter;

internal sealed class LuckyCharacterClientParticipant(ILuckyCharacterPlayerDomainService lucky)
    : IManagedEventClientParticipant
{
    public ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context,
        CancellationToken cancellationToken) => context switch
    {
        ManagedEventClientContext.Entry entry => EntryAsync(entry, cancellationToken),
        // The schedule's own participant refreshes the list when the activity changes.
        ManagedEventClientContext.Refresh => ValueTask.FromResult<IReadOnlyList<ManagedEventClientContribution>>([]),
        ManagedEventClientContext.TownReturn townReturn => TownReturnAsync(townReturn, cancellationToken),
        _ => throw new ArgumentOutOfRangeException(nameof(context)),
    };

    private async ValueTask<IReadOnlyList<ManagedEventClientContribution>> EntryAsync(ManagedEventClientContext.Entry entry,
        CancellationToken cancellationToken)
    {
        var state = await lucky.ReadPlayerStateAsync(entry.Session, entry.At, Subject(entry.Snapshot), cancellationToken)
            .ConfigureAwait(false);
        if (state.Period.Revision == 0) return [];

        var list = new ManagedEventClientContribution(ManagedEventClientAnchor.EntryBeforeSkills, [new LuckyCharacterListMessage(state.Period)]);
        return state.FatigueBurningEnabled is { } accelerated
            ? [list, new(ManagedEventClientAnchor.EntryFatigueAcceleration, [FatigueAccelerationStateMessage.FromBurning(accelerated)])]
            : [list];
    }

    private async ValueTask<IReadOnlyList<ManagedEventClientContribution>> TownReturnAsync(
        ManagedEventClientContext.TownReturn context, CancellationToken cancellationToken)
    {
        if (!context.OwnState) return [];

        var snapshot = context.Snapshot;
        var state = await lucky.ReadPlayerStateAsync(context.Session, context.At, Subject(snapshot), cancellationToken)
            .ConfigureAwait(false);
        return state.FatigueBurningEnabled is { } accelerated
            ? [new(ManagedEventClientAnchor.AfterTownReturn, SkillRefresh(state, snapshot.CharacterEntry.Skills, accelerated))]
            : [];
    }

    private static LuckyCharacterPlayerSubject Subject(SelectCharacterResult snapshot) =>
        new(snapshot.Character.Identity.Job, snapshot.World.Channel.SkillGroup == SkillGroup.Duel);

    internal static GameStateSynchronizationMessage[] SkillRefresh(LuckyCharacterPlayerState state, CharacterSkillsEntryState skills,
        bool accelerated) => [new LuckyCharacterListMessage(state.Period), new SkillStateMessage(skills),
            FatigueAccelerationStateMessage.FromBurning(accelerated)];
}
