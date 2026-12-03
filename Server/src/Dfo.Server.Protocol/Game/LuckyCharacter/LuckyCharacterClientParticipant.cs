using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Characters;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.StateSynchronization;

namespace Dfo.Server.Protocol.Game.LuckyCharacter;

internal sealed class LuckyCharacterClientParticipant(ILuckyCharacterPlayerDomainService lucky,
    ICharacterCurrentStateQueryDomainService currentState, IDungeonParticipationDomainService dungeonParticipation)
    : IManagedEventClientParticipant
{
    public ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context,
        CancellationToken cancellationToken) => context switch
    {
        ManagedEventClientContext.Entry entry => EntryAsync(entry, cancellationToken),
        ManagedEventClientContext.Refresh refresh => RefreshAsync(refresh, cancellationToken),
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

    private async ValueTask<IReadOnlyList<ManagedEventClientContribution>> RefreshAsync(ManagedEventClientContext.Refresh refresh,
        CancellationToken cancellationToken)
    {
        if (refresh.Reason is not EventRefreshReason.ManagedEventChanged change
            || change.EventId != LuckyCharacterEvent.Definition.EventId) return [];

        var session = refresh.Session;
        var state = await lucky.ReadPlayerStateAsync(session, refresh.At, snapshotSubject: null, cancellationToken).ConfigureAwait(false);
        if (state.FatigueBurningEnabled is not { } accelerated || dungeonParticipation.Find(session.CharacterId) is not null)
            return [];

        var current = await currentState.ReadAsync(session, cancellationToken).ConfigureAwait(false);
        return [new(ManagedEventClientAnchor.RefreshTail, SkillRefresh(state, current.CharacterEntry.Skills, accelerated))];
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

    private static GameStateSynchronizationMessage[] SkillRefresh(LuckyCharacterPlayerState state, CharacterSkillsEntryState skills,
        bool accelerated) => [new LuckyCharacterListMessage(state.Period), new SkillStateMessage(skills),
            FatigueAccelerationStateMessage.FromBurning(accelerated)];
}
