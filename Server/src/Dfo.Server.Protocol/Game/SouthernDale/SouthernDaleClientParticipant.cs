using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.World;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.QuestProgress;

namespace Dfo.Server.Protocol.Game.SouthernDale;

internal sealed class SouthernDaleClientParticipant(ICharacterDomainService characters, IQuestQueryDomainService quests) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context,
        CancellationToken cancellationToken)
    {
        if (context is not ManagedEventClientContext.Refresh
            { Reason: EventRefreshReason.ManagedEventChanged change }
            || change.EventId != SouthernDaleEntranceEvent.Definition.EventId)
            return [];

        var frame = await AvailableQuestProjection.ReadAsync(characters, quests, context.Session, cancellationToken).ConfigureAwait(false);
        return [new(ManagedEventClientAnchor.RefreshTail, [frame])];
    }
}
