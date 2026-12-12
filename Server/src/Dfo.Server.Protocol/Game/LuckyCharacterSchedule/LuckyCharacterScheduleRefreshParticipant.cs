using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Events;
using Dfo.Server.Protocol.Game.LuckyCharacter;
using Dfo.Server.Protocol.Game.ManagedEvents;

namespace Dfo.Server.Protocol.Game.LuckyCharacterSchedule;

/// <summary>
/// A schedule change can turn fatigue burning on for a player already in town, so the lucky list, skills and
/// acceleration state are sent again; a player inside a dungeon sees them on return to town.
/// </summary>
internal sealed class LuckyCharacterScheduleRefreshParticipant(ILuckyCharacterPlayerDomainService lucky,
    ICharacterCurrentStateQueryDomainService currentState, IDungeonParticipationDomainService dungeonParticipation)
    : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context,
        CancellationToken cancellationToken)
    {
        if (context is not ManagedEventClientContext.Refresh { Reason: EventRefreshReason.ManagedEventChanged change } refresh
            || change.EventId != LuckyCharacterEvent.Definition.EventId) return [];

        var session = refresh.Session;
        var state = await lucky.ReadPlayerStateAsync(session, refresh.At, snapshotSubject: null, cancellationToken).ConfigureAwait(false);
        if (state.FatigueBurningEnabled is not { } accelerated || dungeonParticipation.Find(session.CharacterId) is not null)
            return [];

        var current = await currentState.ReadAsync(session, cancellationToken).ConfigureAwait(false);
        return [new(ManagedEventClientAnchor.RefreshTail,
            LuckyCharacterClientParticipant.SkillRefresh(state, current.CharacterEntry.Skills, accelerated))];
    }
}
